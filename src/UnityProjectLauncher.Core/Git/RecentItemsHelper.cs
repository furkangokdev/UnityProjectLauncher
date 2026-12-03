namespace UnityProjectLauncher.Core.Git;

public static class RecentItemsHelper
{
    public static void Remember(IList<string> items, string value, int maxItems)
    {
        if (string.IsNullOrWhiteSpace(value) || maxItems <= 0)
        {
            return;
        }

        var normalized = value.Trim();
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (string.Equals(items[i], normalized, StringComparison.OrdinalIgnoreCase))
            {
                items.RemoveAt(i);
            }
        }

        items.Insert(0, normalized);
        while (items.Count > maxItems)
        {
            items.RemoveAt(items.Count - 1);
        }
    }

    public static bool Contains(IEnumerable<string> items, string value) =>
        items.Any(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
}
