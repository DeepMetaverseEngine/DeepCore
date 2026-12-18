using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

public class PagedBindingList<T> : BindingList<T>
{
    public BindingList<T> AllItems { get; private set; } = new BindingList<T>();
    public int PageSize { get; set; } = 20;
    public int CurrentPage { get; private set; } = 1;
    public int TotalPages => (int)Math.Ceiling((double)AllItems.Count / PageSize);

    public PagedBindingList(IEnumerable<T> items, int pageSize = 20)
    {
        PageSize = pageSize;
        AllItems = new BindingList<T>(items.ToList());
        LoadPage(1);
    }

    public void LoadPage(int page)
    {
        this.Clear();
        CurrentPage = Math.Max(1, Math.Min(page, TotalPages));
        var pageItems = AllItems.Skip((CurrentPage - 1) * PageSize).Take(PageSize);
        foreach (var item in pageItems)
            this.Add(item);
    }

    public new void Refresh()
    {
        // 只在全量数据大变动时调用
        LoadPage(CurrentPage);
    }

    public void AddToAll(T item)
    {
        AllItems.Add(item);
        int index = AllItems.IndexOf(item);
        int start = (CurrentPage - 1) * PageSize;
        int end = start + PageSize - 1;
        if (index >= start && index <= end)
        {
            // 插入到当前页正确位置
            int insertIndex = index - start;
            this.Insert(insertIndex, item);
        }
    }

    public void RemoveFromAll(T item)
    {
        int index = AllItems.IndexOf(item);
        AllItems.Remove(item);
        int start = (CurrentPage - 1) * PageSize;
        int end = start + PageSize - 1;
        if (index >= start && index <= end && this.Contains(item))
        {

            this.Remove(item);
            // 尝试补一个
            int nextIndex = start + this.Count; // 当前页已移除，Count已-1
            if (nextIndex < AllItems.Count)
            {
                this.Add(AllItems[nextIndex]);
            }
        }

    }

    public void SetAll(IEnumerable<T> items)
    {
        AllItems = new BindingList<T>(items.ToList());
        LoadPage(1);
    }

}