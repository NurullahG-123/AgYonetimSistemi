using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

public readonly record struct MapPoint(double X, double Y);

/// <summary>
/// Topoloji haritası için otomatik yerleşim. Her bağlı ağ, sınır cihazından (firewall/router) başlayan
/// soldan sağa bir ağaç olarak dizilir; bağlantısı olmayan cihazlar en alta ızgara halinde konur.
/// </summary>
public static class TopologyLayout
{
    public const double ColumnWidth = 330, RowHeight = 66;
    private const int IsolatedPerRow = 6;

    public static Dictionary<int, MapPoint> Compute(IReadOnlyCollection<Device> devices, IEnumerable<NetworkLink> links)
    {
        var neighbors = devices.ToDictionary(d => d.Id, _ => new List<int>());
        foreach (var link in links)
        {
            if (!neighbors.TryGetValue(link.SourceDeviceId, out var a) || !neighbors.TryGetValue(link.TargetDeviceId, out var b)) continue;
            a.Add(link.TargetDeviceId);
            b.Add(link.SourceDeviceId);
        }

        var result = new Dictionary<int, MapPoint>();
        double nextRow = 0;

        var roots = devices.Where(d => neighbors[d.Id].Count > 0)
            .OrderBy(d => d is Firewall ? 0 : d is Router ? 1 : 2)
            .ThenByDescending(d => neighbors[d.Id].Count).ThenBy(d => d.Id);
        foreach (var root in roots)
        {
            if (result.ContainsKey(root.Id)) continue;
            PlaceTree(root.Id, neighbors, result, ref nextRow);
            nextRow += 0.5; // ayrı ağlar arasında boşluk
        }

        int index = 0;
        foreach (var device in devices.Where(d => neighbors[d.Id].Count == 0).OrderBy(d => d.Name))
        {
            result[device.Id] = new MapPoint(index % IsolatedPerRow * ColumnWidth, (nextRow + index / IsolatedPerRow) * RowHeight);
            index++;
        }
        return result;
    }

    /// <summary>Genişlik öncelikli ağaç kurar; yapraklar ardışık satırlara, üst cihazlar alt cihazlarının ortasına yerleşir.</summary>
    private static void PlaceTree(int root, Dictionary<int, List<int>> neighbors, Dictionary<int, MapPoint> result, ref double nextRow)
    {
        var depth = new Dictionary<int, int> { [root] = 0 };
        var children = new Dictionary<int, List<int>>();
        var queue = new Queue<int>([root]);
        while (queue.TryDequeue(out var id))
        {
            children[id] = [];
            foreach (var next in neighbors[id])
            {
                if (!depth.TryAdd(next, depth[id] + 1)) continue;
                children[id].Add(next);
                queue.Enqueue(next);
            }
        }

        double row = nextRow;
        double Place(int id)
        {
            var rows = children[id].Select(Place).ToList();
            double y = rows.Count == 0 ? row++ : (rows[0] + rows[^1]) / 2;
            result[id] = new MapPoint(depth[id] * ColumnWidth, y * RowHeight);
            return y;
        }
        Place(root);
        nextRow = row;
    }
}
