#nullable enable
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DeepCore.Reflection;
using DeepCore.Xml;
using DeepEditor.Contracts;
using DeepMetaGame.Data;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class TemplateTools
{
    // Only serialized data fields can be addressed. Never invoke a user-supplied
    // method, load an assembly by name or use server-side expressions as paths.
    private static readonly ConcurrentDictionary<Type, FieldInfo[]> FieldsByType = new();
    private static FieldInfo[] Fields(Type type) => FieldsByType.GetOrAdd(type, t =>
        t.GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(f => f.GetCustomAttribute<XmlSerializableAttribute>()?.NoSerialize != true)
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray());

    private static bool Writable(FieldInfo field) => !field.IsInitOnly &&
        !(field.DeclaringType == typeof(TemplateData) && field.Name is nameof(TemplateData.ID) or nameof(TemplateData.EditorPath));

    private static bool Scalar(Type type) => type.IsEnum || type.IsPrimitive ||
        type == typeof(string) || type == typeof(decimal);

    private static Type? ElementType(Type type) => type.IsArray ? type.GetElementType() :
        type.GetInterfaces().Append(type).FirstOrDefault(i =>
            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IList<>))?.GenericTypeArguments[0];

    private static IEnumerable<Type> Choices(Type type) => Codec.AllTypes.Select(c => c.MessageType)
        .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && type.IsAssignableFrom(t) &&
            typeof(DeepCore.IO.ISerializable).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
        .Distinct().OrderBy(t => t.FullName, StringComparer.Ordinal);

    private sealed record Slot(Type Type, object? Value, Action<object?> Set);

    private static readonly Regex PathPattern = new(
        @"^(?:[\p{L}_][\p{L}\p{Nd}_]*|\[\d+\])(?:\.[\p{L}_][\p{L}\p{Nd}_]*|\[\d+\])*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static Slot FindSlot(object target, string path)
    {
        var slot = new Slot(target.GetType(), target, _ => throw Invalid("Cannot replace the root object."));
        if (string.IsNullOrEmpty(path)) return slot;
        if (path.Length > 1024 || !PathPattern.IsMatch(path)) throw Invalid($"Invalid path '{path}'.");
        foreach (Match part in Regex.Matches(path, @"[^.\[]+"))
        {
            var parent = slot;
            var owner = parent.Value ?? throw Invalid($"Null parent in '{path}'.");
            var token = part.Value;
            if (token.EndsWith(']'))
            {
                if (owner is not IList list || !int.TryParse(token[..^1], out var index) || index < 0 || index >= list.Count)
                    throw Invalid($"Index out of range in '{path}'.");
                slot = new Slot(ElementType(list.GetType()) ?? typeof(object), list[index], value => list[index] = value);
            }
            else
            {
                var field = Fields(owner.GetType()).FirstOrDefault(f => f.Name == token)
                    ?? throw Invalid($"Unknown field '{token}' in '{path}'.");
                slot = new Slot(field.FieldType, field.GetValue(owner), value =>
                {
                    if (!Writable(field)) throw Invalid($"Read-only field '{token}'.");
                    field.SetValue(owner, value);
                    if (owner.GetType().IsValueType) parent.Set(owner);
                });
            }
        }
        return slot;
    }

    public static object? ReadPath(object target, string path) => FindSlot(target, path).Value;

    public static object Resolve(object target, string path) =>
        ReadPath(target, path) ?? throw Invalid($"'{path}' is null.");

    private static object? ConvertValue(Type declared, JsonNode? value)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (value == null)
        {
            if (!declared.IsValueType || type != declared) return null;
            throw Invalid($"Cannot set {type.Name} to null.");
        }
        if (type.IsEnum)
        {
            if (!Enum.TryParse(type, value.ToString(), false, out object? result) ||
                (!type.IsDefined(typeof(FlagsAttribute)) && !Enum.IsDefined(type, result)))
                throw Invalid($"Unknown {type.Name} value '{value}'.");
            return result;
        }
        if (Scalar(type))
        {
            var result = value.Deserialize(type, JsonSerializerOptions.Default);
            if (result is float f && !float.IsFinite(f) || result is double d && !double.IsFinite(d))
                throw Invalid("Number must be finite.");
            return result;
        }
        if (value is JsonArray items && ElementType(type) is { } itemType)
        {
            if (type.IsArray)
            {
                Array array = Array.CreateInstance(itemType, items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(ConvertValue(itemType, items[i]), i);
                return array;
            }
            var list = (IList)Activator.CreateInstance(type)!;
            foreach (var item in items) list.Add(ConvertValue(itemType, item));
            return list;
        }
        if (value is not JsonObject obj || type == typeof(object) || typeof(Type).IsAssignableFrom(type)
            || typeof(Delegate).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type))
            throw Invalid($"Expected typed fields for {type.FullName}.");
        if (obj["$type"] is JsonNode choice)
        {
            var name = choice.GetValue<string>();
            if (name != type.FullName || type.IsAbstract)
                type = Choices(type).FirstOrDefault(t => t.FullName == name)
                    ?? throw Invalid($"'{name}' is not a registered {type.Name}.");
        }
        if (type.IsAbstract || type.IsInterface) throw Invalid($"Supply a concrete $type for {type.Name}.");
        var instance = Activator.CreateInstance(type) ?? throw Invalid($"Cannot instantiate {type.Name}.");
        foreach (var (name, child) in obj)
        {
            if (name == "$type") continue;
            var field = Fields(type).FirstOrDefault(f => f.Name == name && Writable(f))
                ?? throw Invalid($"Unknown or read-only field '{name}' on {type.Name}.");
            field.SetValue(instance, ConvertValue(field.FieldType, child));
        }
        return instance;
    }

    /// <summary>Apply ordered edits to a detached model. Discard the model if any edit fails.</summary>
    public static void Apply(object target, JsonArray changes)
    {
        foreach (var node in changes)
        {
            try
            {
                if (node is not JsonObject change) throw Invalid("Expected an object for each change.");
                string op = change["op"]?.GetValue<string>() ?? "set";
                var path = change["path"]?.GetValue<string>() ?? throw Invalid("Missing change path.");
                if (op != "remove" && !change.ContainsKey("value")) throw Invalid("Missing change value.");
                var value = change["value"];
                int? index = change["index"]?.GetValue<int>();
                if (op is "remove" or "insert" && index == null && path.EndsWith(']'))
                {
                    int start = path.LastIndexOf('[');
                    if (start < 0 || !int.TryParse(path[(start + 1)..^1], out int position))
                        throw Invalid($"Bad index in '{path}'.");
                    path = path[..start];
                    index = position;
                }
                var slot = FindSlot(target, path);
                if (op == "set")
                {
                    if (index != null) throw Invalid("Use a path such as 'Values[0]' for set.");
                    slot.Set(ConvertValue(slot.Type, value));
                    continue;
                }
                if (op is not ("add" or "insert" or "remove")) throw Invalid($"Unknown operation '{op}'.");
                if (op == "remove" && index == null)
                {
                    slot.Set(slot.Type.IsValueType ? Activator.CreateInstance(slot.Type) : null);
                    continue;
                }
                var type = slot.Value?.GetType() ?? slot.Type;
                var element = ElementType(type) ?? throw Invalid($"Expected a list or array at '{path}'.");
                var list = (IList?)slot.Value ?? (IList)(type.IsArray ?
                    Array.CreateInstance(element, 0) : Activator.CreateInstance(type)!);
                int at = index ?? (op == "add" ? list.Count : throw Invalid("Missing index."));
                bool remove = op == "remove";
                if (at < 0 || at > list.Count || (remove && at == list.Count))
                    throw Invalid($"Index {at} out of range at '{path}'.");
                var item = remove ? null : ConvertValue(element, value);
                if (list is Array array)
                {
                    var resized = Array.CreateInstance(element, array.Length + (remove ? -1 : 1));
                    Array.Copy(array, resized, at);
                    if (!remove) resized.SetValue(item, at);
                    int from = remove ? at + 1 : at;
                    Array.Copy(array, from, resized, remove ? at : at + 1, array.Length - from);
                    slot.Set(resized);
                }
                else
                {
                    if (remove) list.RemoveAt(at);
                    else list.Insert(at, item);
                    if (slot.Value == null) slot.Set(list);
                }
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or JsonException
                                       or FormatException or OverflowException or MissingMethodException)
            {
                throw Invalid(e.Message);
            }
        }
    }

    public static JsonNode? Describe(object? value, int depth = 4)
    {
        int budget = 10000;
        return Visit(value, Math.Clamp(depth, 0, 24));

        JsonNode? Visit(object? item, int level)
        {
            budget--;
            if (item == null) return null;
            if (item is Type type) return type.FullName;
            var t = item.GetType();
            if (t.IsEnum) return item.ToString();
            // Built-in abilities use infinity as a sentinel (e.g. unlimited range).
            // Keep JSON standards-compliant even when a projected field has it.
            if (item is float f && !float.IsFinite(f) || item is double d && !double.IsFinite(d))
                return Convert.ToString(item, System.Globalization.CultureInfo.InvariantCulture);
            if (Scalar(t)) return Wire.Node(item);
            if (level == 0 || budget < 0)
                return new JsonObject { ["$type"] = t.FullName, ["$truncated"] = true, ["count"] = (item as ICollection)?.Count };
            if (item is IList list)
            {
                var array = new JsonArray();
                foreach (var child in list)
                {
                    array.Add(Visit(child, level - 1));
                    if (budget < 0) break;
                }
                return array;
            }
            var fields = new JsonObject { ["$type"] = t.FullName };
            if (item is IDictionary dict)
            {
                foreach (DictionaryEntry pair in dict)
                {
                    fields[pair.Key.ToString()!] = Visit(pair.Value, level - 1);
                    if (budget < 0) break;
                }
            }
            else foreach (var field in Fields(t))
            {
                fields[field.Name] = Visit(field.GetValue(item), level - 1);
                if (budget < 0) break;
            }
            if (budget < 0) fields["$truncated"] = true;
            return fields;
        }
    }

    private static JsonObject Schema(string kind, Type type)
    {
        var model = ElementType(type) ?? type;
        return new JsonObject
        {
            ["kind"] = kind,
            ["type"] = type.FullName,
            ["elementType"] = model == type ? null : model.FullName,
            ["choices"] = Wire.Node(Choices(model).Select(t => t.FullName)),
            ["fields"] = Wire.Node(Fields(model).Select(f =>
            {
                var desc = f.GetCustomAttribute<DescAttribute>();
                var linked = f.GetCustomAttribute<TemplateIDAttribute>()?.TemplateType ??
                             f.GetCustomAttribute<TemplatesIDAttribute>()?.TemplateType;
                var element = ElementType(f.FieldType);
                var underlying = element ?? f.FieldType;
                return new
                {
                    name = f.Name, type = f.FieldType.FullName, elementType = element?.FullName,
                    description = desc?.Desc, category = desc?.Category, writable = Writable(f),
                    reference = linked?.FullName, resource = f.GetCustomAttribute<ResourceIDAttribute>()?.ResType.ToString(),
                    values = underlying.IsEnum ? Enum.GetNames(underlying) : null,
                    polymorphic = underlying.IsAbstract || underlying.IsInterface
                };
            }))
        };
    }
}
