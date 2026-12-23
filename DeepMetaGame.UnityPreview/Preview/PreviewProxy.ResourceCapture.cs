using System;
using System.Collections;
using DeepMetaGame.Data.ZoneEditor;
using UnityEngine;

namespace DeepMetaGame.Unity.Preview.Preview
{
    public partial class PreviewProxy
    {
        private string pendingCapture;

        // Use the existing notification type so the serialized game protocol
        // stays unchanged. The marker applies to exactly the next preview.
        private bool ReadCaptureMarker(DeepCore.IO.ISerializable message)
        {
            const string prefix = "deepeditor-frame-";
            if (message is not MsgPluginLog { message: string text } ||
                !text.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string token = text.Substring(prefix.Length);
            int cut = token.IndexOf('-');
            pendingCapture = cut == 32 && Guid.TryParseExact(token.Substring(0, cut), "N", out _) &&
                token.Substring(cut + 1) is "initial" or "final" ? token : null;
            return true;
        }

        private static bool HasGeometry(Renderer renderer)
        {
            if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.bounds.size.sqrMagnitude < 1e-8f || !renderer.sharedMaterial) return false;
            if (renderer is SpriteRenderer sprite) return sprite.sprite && sprite.color.a > 0;
            Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (!mesh || mesh.vertexCount < 3) return false;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetIndexCount(i) >= 3) return true;
            return false;
        }

        private IEnumerator VerifyResourceFrame(ResourceDisplay display, string token)
        {
            // Inspect the loaded asset only. Editor handles, unit labels and
            // particles from the background are not evidence for a prefab.
            RTG.TargetObject = null;
            yield return null;
            yield return null;
            float deadline = Time.realtimeSinceStartup + 4f;
            // A previous asset may have left the editor camera looking straight
            // down. Face the front of the asset from +Z, away from the
            // runtime scene behind the camera, for both capture passes.
            var forward = Quaternion.Euler(15f, 180f, 0f) * Vector3.forward;
            int framingPasses = 0;
            int visibleFrames = 0;
            while (display && lastFocus == display && Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForEndOfFrame();
                if (!display || lastFocus != display) yield break;
                var root = display.MainRes?.gameObject;
                var camera = RTG.MainCamera;
                if (!root || !camera || !camera.isActiveAndEnabled) continue;
                bool any = false, visible = false;
                Bounds bounds = default;
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                {
                    if (!HasGeometry(r) || (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                    if (!any) bounds = r.bounds;
                    else bounds.Encapsulate(r.bounds);
                    any = true;
                    visible |= r.isVisible && GeometryUtility.TestPlanesAABB(planes, r.bounds);
                }
                if (any && (framingPasses < 2 || Vector3.Dot(camera.transform.forward, forward) < .999f))
                {
                    var radius = Mathf.Max(.01f, bounds.extents.magnitude);
                    var halfFov = Mathf.Clamp(camera.fieldOfView, 10f, 150f) * Mathf.Deg2Rad * .5f;
                    float distance = radius + Mathf.Max(camera.nearClipPlane * 2f,
                        1.4f * radius / (Mathf.Tan(halfFov) * Mathf.Min(1f, camera.aspect)));
                    RTG.SetCamera(bounds.center - forward * distance, bounds.center);
                    // Camera-facing meshes recalculate their bounds after rotation.
                    framingPasses++;
                    visibleFrames = 0;
                    continue;
                }
                visibleFrames = visible ? visibleFrames + 1 : 0;
                if (visibleFrames < 2) continue;
                PLog("deepeditor-visible-" + token);
                yield break;
            }
        }
    }
}
