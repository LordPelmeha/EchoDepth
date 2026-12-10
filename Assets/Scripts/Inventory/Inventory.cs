using System.Collections.Generic;

public class Inventory
{
    private readonly List<string> _items = new List<string>();

    public int Count => _items.Count;

    public bool Add(string item)
    {
        if (_items.Contains(item)) return false;
        _items.Add(item);
        return true;
    }

    public bool Has(string item) => _items.Contains(item);

    public bool Remove(string item) => _items.Remove(item);
}
