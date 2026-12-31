using System.Globalization;
using System.Text.RegularExpressions;

namespace Kindred;

public enum GraphKind { Tree, Fan, Radial, Sun, Timeline }

public enum RadialEdgeKind { Line, Couple, Extra, Path }

public sealed record FanCell(int? Id, int Generation, double Start, double End, int Branch);

public sealed record RadialNode(int Id, int Depth, double X, double Y, double Radius, double Angle);

public sealed record RadialEdge(int A, int B, RadialEdgeKind Kind);

public sealed record SunNode(int Id, int Depth, double Start, double End, int Branch, int Weight);

public sealed record TimelineRow(int Id, int BirthYear, int? DeathYear);

public sealed record QualityGap(string Key, string Title, string Hint, IReadOnlyList<int> People);

public sealed class FanModel
{
    public int CenterId { get; init; }
    public int MaxGenerations { get; init; }
    public int FilledGenerations { get; init; }
    public bool HasAncestors => FilledGenerations > 0;
    public IReadOnlyList<FanCell> Cells { get; init; } = [];
    public int PeopleCount { get; init; }
    public int EmptyCount { get; init; }
    public int? MultiParentId { get; init; }
    public int MultiParentCount { get; init; }
    public int MultiParentPeople { get; init; }
    public bool DeeperExists { get; init; }
}

public sealed class RadialModel
{
    public int CenterId { get; init; }
    public bool All { get; init; }
    public int ComponentSize { get; init; }
    public int Shown { get; init; }
    public int MaxDepth { get; init; }
    public int Hidden => ComponentSize - Shown;
    public int OtherPeople { get; init; }
    public int OtherComponents { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double Step { get; init; }
    public IReadOnlyList<RadialNode> Nodes { get; init; } = [];
    public IReadOnlyList<RadialEdge> Edges { get; init; } = [];
    public IReadOnlyDictionary<int, int> Depths { get; init; } = new Dictionary<int, int>();
    public IReadOnlyDictionary<int, int> TreeParent { get; init; } = new Dictionary<int, int>();
}

public sealed record RadialSelection(IReadOnlySet<string> Path, bool Outside, bool Unreachable);

public sealed class SunModel
{
    public int RootId { get; init; }
    public IReadOnlyList<SunNode> Nodes { get; init; } = [];
    public int Descendants { get; init; }
    public int Generations { get; init; }
    public int DirectChildren { get; init; }
    public int LeafChildren { get; init; }
    public int LargestBranchId { get; init; }
    public int LargestBranchCount { get; init; }
    public int Truncated { get; init; }
    public bool HasDescendants => Descendants > 0;
}

public sealed class TimelineModel
{
    public IReadOnlyList<TimelineRow> Rows { get; init; } = [];
    public int TotalPeople { get; init; }
    public int Undated => TotalPeople - Rows.Count;
    public int WithBothDates { get; init; }
    public double? AverageAge { get; init; }
    public int AverageAgeCount { get; init; }
    public int MinYear { get; init; }
    public int MaxYear { get; init; }
    public int NowYear { get; init; }
    public int LongestAge { get; init; }
    public int LongestId { get; init; }
}

public static class Charts
{
    public const int FanGenerations = 5;
    public const int SunGenerations = 5;

    public static readonly (string Key, string Label)[] SliceOptions =
    [
        ("all", "Все"),
        ("ancestors", "Предки выбранного"),
        ("descendants", "Потомки выбранного"),
        ("1900_1950", "Рождённые в 1900–1950"),
        ("noyear", "Без года рождения"),
        ("female", "Женщины"),
        ("male", "Мужчины"),
        ("dead", "Умершие"),
        ("nosources", "Без источников"),
        ("documented", "С подтверждением (документ)"),
        ("nothypothesis", "Без гипотез"),
        ("hypotheses", "Только гипотезы"),
        ("nophoto", "Без фотографии"),
        ("noplace", "Без места рождения"),
        ("noroots", "Без родителей")
    ];

    static readonly Regex YearPattern = new(@"(?<!\d)(1[89]\d{2}|20\d{2})(?!\d)", RegexOptions.Compiled);

    public static int? Year(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var match = YearPattern.Match(value);
        return match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }

    public static string Given(Person p) => p.Given != "" ? p.Given : p.Name;

    public static string ShortName(Person p) => p.Given != ""
        ? (p.Surname != "" ? p.Given + " " + p.Surname : p.Given)
        : p.Name;

    public static string LabelShort(Person p) => p.Given != ""
        ? (p.Surname != "" ? p.Given + " " + p.Surname[..1] + "." : p.Given)
        : p.Name;

    public static string Initials(Person p)
    {
        var words = (p.Given != "" ? p.Given + " " + p.Surname : p.Name)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    public static string Tooltip(Person p) => $"{p.DisplayName()} · {DatesText(p)}";

    public static string Tip(Person p, string? extra = null)
    {
        var status = p.Status switch { "Умер" => "умер(ла)", "Жив" => "жив(а)", _ => "статус неизвестен" };
        var lines = new List<string> { p.DisplayName(), DatesText(p) + " · " + SexLabel(p) + " · " + status };
        if (!string.IsNullOrWhiteSpace(p.Confidence)) lines.Add("уверенность: " + p.Confidence);
        if (!string.IsNullOrWhiteSpace(extra)) lines.Add(extra);
        return string.Join("\n", lines);
    }

    public static string DatesText(Person p)
    {
        var birth = p.Birth == "" ? "" : LifeDate.Parse(p.Birth).Format(true);
        var death = p.Death == "" ? (p.Status == "Умер" ? "†" : "") : LifeDate.Parse(p.Death).Format(true);
        if (birth == "" && death == "") return p.Status == "Умер" ? "† дата не указана" : "даты не указаны";
        if (death == "" && p.Status != "Умер") return birth;
        return (birth == "" ? "?" : birth) + " — " + death;
    }

    public static string SexLabel(Person p) => p.Sex switch { "Ж" => "женщина", "М" => "мужчина", _ => "пол не указан" };

    public static string SexClass(Person p) => p.Sex switch { "Ж" => "sex-f", "М" => "sex-m", _ => "sex-u" };

    static int SexRank(Person p) => p.Sex switch { "М" => 0, "Ж" => 1, _ => 2 };

    /// <summary>Approximate Fira Sans text width used to keep SVG labels inside sectors.</summary>
    public static double TextWidth(string text, double size, int weight)
    {
        double width = 0;
        foreach (var ch in text)
            width += ch switch
            {
                ' ' => 0.29,
                '.' or ',' or '·' or ':' or ';' => 0.27,
                '!' or '?' or 'i' or 'l' or 'j' or 'I' => 0.32,
                '—' or '–' => 0.56,
                >= 'А' and <= 'я' => 0.56,
                >= 'A' and <= 'Z' => 0.64,
                >= '0' and <= '9' => 0.58,
                _ => 0.52
            } * size;
        return width * (weight >= 600 ? 1.05 : 1);
    }

    public readonly record struct TextFit(string Text, double Size, int Weight);

    public static TextFit? TryFit(string text, double maxWidth, double size, int weight, double minSize = 8.5)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 4) return null;
        double fs = size;
        while (fs > minSize && TextWidth(text, fs, weight) > maxWidth) fs -= 0.5;
        if (TextWidth(text, fs, weight) <= maxWidth) return new TextFit(text, fs, weight);
        var shortened = text;
        while (shortened.Length > 1 && TextWidth(shortened + "…", fs, weight) > maxWidth) shortened = shortened[..^1];
        return TextWidth(shortened + "…", fs, weight) <= maxWidth ? new TextFit(shortened + "…", fs, weight) : null;
    }

    public static TextFit? Pick(double maxWidth, params (string Text, double Size, int Weight)[] candidates)
    {
        foreach (var (text, size, weight) in candidates)
            if (!string.IsNullOrEmpty(text) && TextWidth(text, size, weight) <= maxWidth)
                return new TextFit(text, size, weight);
        return null;
    }

    public static string LinkKey(int a, int b) => a < b ? $"{a}-{b}" : $"{b}-{a}";

    public static FanModel Fan(Tree tree, int centerId, int maxGenerations = FanGenerations, IReadOnlySet<int>? collapsed = null)
    {
        var people = tree.People.ToDictionary(p => p.Id);
        if (!people.TryGetValue(centerId, out _))
            return new FanModel { CenterId = centerId, MaxGenerations = maxGenerations };
        maxGenerations = Math.Clamp(maxGenerations, 1, FanGenerations);
        var parentMap = tree.Links.Where(l => !l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B))
            .GroupBy(l => l.B)
            .ToDictionary(g => g.Key, g => g.Select(l => l.A).Distinct()
                .OrderBy(id => SexRank(people[id])).ThenBy(id => id).ToList());

        var cells = new List<FanCell>();
        var multiParents = new Dictionary<int, int>();
        void AddEmpty(int generation, double start, double end, int branch)
        {
            if (generation > maxGenerations) return;
            cells.Add(new FanCell(null, generation, start, end, branch));
            if (generation == maxGenerations) return;
            double mid = (start + end) / 2;
            AddEmpty(generation + 1, start, mid, branch);
            AddEmpty(generation + 1, mid, end, branch);
        }
        void Walk(int id, int generation, double start, double end, int branch)
        {
            cells.Add(new FanCell(id, generation, start, end, branch));
            if (generation >= maxGenerations) return;
            if (collapsed is not null && collapsed.Contains(id)) return;
            var parents = parentMap.TryGetValue(id, out var list) ? list : [];
            if (parents.Count > 2) multiParents[id] = parents.Count;
            int slots = parents.Count switch { 0 => 2, 1 => 2, _ => parents.Count };
            double span = (end - start) / slots;
            for (int i = 0; i < slots; i++)
            {
                int? parentId = i < parents.Count ? parents[i] : null;
                double a0 = start + span * i, a1 = a0 + span;
                int nextBranch = branch;
                if (generation == 0) nextBranch = i == 0 ? 0 : i == 1 ? 2 : 3;
                else if (generation == 1) nextBranch = branch == 0 ? (i == 0 ? 0 : 1) : (i == 0 ? 2 : 3);
                if (parentId is int pid) Walk(pid, generation + 1, a0, a1, nextBranch);
                else AddEmpty(generation + 1, a0, a1, nextBranch);
            }
        }
        Walk(centerId, 0, 180, 360, 0);
        int filled = cells.Where(c => c.Id != null && c.Generation > 0).Select(c => c.Generation).DefaultIfEmpty(0).Max();
        int shownGeneration = Math.Max(1, filled);
        var shown = cells.Where(c => c.Generation <= shownGeneration).ToList();
        var unique = shown.Where(c => c.Id != null).Select(c => c.Id!.Value).ToHashSet();
        var multi = multiParents.Where(kv => unique.Contains(kv.Key)).ToList();
        bool deeper = shown.Any(c => c.Id is int id && c.Generation == maxGenerations
            && parentMap.TryGetValue(id, out var ps) && ps.Count > 0);
        return new FanModel
        {
            CenterId = centerId,
            MaxGenerations = maxGenerations,
            FilledGenerations = filled,
            Cells = shown,
            PeopleCount = unique.Count,
            EmptyCount = shown.Count(c => c.Id == null && c.Generation >= 1),
            MultiParentId = multi.Count > 0 ? multi[0].Key : null,
            MultiParentCount = multi.Count > 0 ? multi[0].Value : 0,
            MultiParentPeople = multi.Count,
            DeeperExists = deeper
        };
    }

    public static RadialModel Radial(Tree tree, int centerId, int? maxDepth = null)
    {
        var people = tree.People.ToDictionary(p => p.Id);
        if (!people.TryGetValue(centerId, out _))
            return new RadialModel { CenterId = centerId, All = maxDepth is null };
        var parents = tree.Links.Where(l => !l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B))
            .GroupBy(l => l.B).ToDictionary(g => g.Key, g => g.Select(l => l.A).Distinct()
                .OrderBy(id => SexRank(people[id])).ThenBy(id => id).ToList());
        var children = tree.Links.Where(l => !l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B))
            .GroupBy(l => l.A).ToDictionary(g => g.Key, g => g.Select(l => l.B).Distinct()
                .OrderBy(id => Year(people[id].Birth) ?? 9999).ThenBy(id => id).ToList());
        var spouses = tree.Links.Where(l => l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B))
            .GroupBy(l => l.A).ToDictionary(g => g.Key, g => g.Select(l => l.B).Distinct().OrderBy(id => id).ToList());
        foreach (var l in tree.Links.Where(l => l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B)))
        {
            if (!spouses.TryGetValue(l.B, out var list)) spouses[l.B] = list = [];
            if (!list.Contains(l.A)) list.Add(l.A);
        }
        foreach (var list in spouses.Values) list.Sort();

        IEnumerable<int> Neighbors(int id)
        {
            if (parents.TryGetValue(id, out var ps)) foreach (var v in ps) yield return v;
            if (children.TryGetValue(id, out var cs)) foreach (var v in cs) yield return v;
            if (spouses.TryGetValue(id, out var ss)) foreach (var v in ss) yield return v;
        }

        var depth = new Dictionary<int, int> { [centerId] = 0 };
        var bfsParent = new Dictionary<int, int>();
        var order = new List<int> { centerId };
        for (int i = 0; i < order.Count; i++)
        {
            int u = order[i];
            foreach (var v in Neighbors(u))
                if (depth.TryAdd(v, depth[u] + 1))
                {
                    bfsParent[v] = u;
                    order.Add(v);
                }
        }
        int componentSize = order.Count;
        int otherPeople = people.Count - componentSize;
        var seen = new HashSet<int>(order);
        int otherComponents = 0;
        foreach (var p in tree.People)
        {
            if (!seen.Add(p.Id)) continue;
            otherComponents++;
            var stack = new Stack<int>();
            stack.Push(p.Id);
            while (stack.Count > 0)
                foreach (var v in Neighbors(stack.Pop()))
                    if (seen.Add(v)) stack.Push(v);
        }
        int maxAll = order.Max(id => depth[id]);
        int effectiveDepth = maxDepth is int requested ? Math.Clamp(requested, 0, maxAll) : maxAll;
        var included = order.Where(id => depth[id] <= effectiveDepth).ToList();
        var inc = included.ToHashSet();

        var kids = included.ToDictionary(id => id, _ => new List<int>());
        foreach (var id in included)
            if (id != centerId && bfsParent.TryGetValue(id, out var p) && inc.Contains(p))
                kids[p].Add(id);
        var size = new Dictionary<int, int>();
        for (int i = included.Count - 1; i >= 0; i--)
        {
            int id = included[i];
            int total = 1;
            foreach (var c in kids[id]) total += size[c];
            size[id] = total;
        }
        var angle = new Dictionary<int, double> { [centerId] = 0 };
        void Place(int id, double a0, double a1)
        {
            var cs = kids[id];
            if (cs.Count == 0) return;
            double total = cs.Sum(c => size[c]);
            double cur = a0;
            foreach (var c in cs)
            {
                double span = (a1 - a0) * size[c] / total;
                angle[c] = cur + span / 2;
                Place(c, cur, cur + span);
                cur += span;
            }
        }
        if (kids[centerId].Count > 0)
        {
            double total = kids[centerId].Sum(c => size[c]);
            double cur = -Math.PI / 2;
            foreach (var c in kids[centerId])
            {
                double span = Math.PI * 2 * size[c] / total;
                angle[c] = cur + span / 2;
                Place(c, cur, cur + span);
                cur += span;
            }
        }

        bool all = maxDepth is null;
        double step = all ? 58 : 82;
        double maxR = effectiveDepth * step;
        double marginX = all ? 120 : 160;
        double marginY = all ? 66 : 76;
        double width = Math.Max(2 * (maxR + marginX), 900);
        double height = Math.Max(2 * (maxR + marginY), 360);
        double cx = width / 2, cy = height / 2;
        double NodeRadius(int d) => d == 0 ? 28 : all ? Math.Max(5.5, 14 - d * 1.05) : d <= 4 ? new[] { 28.0, 17, 14.5, 13, 12 }[d] : 11;
        var nodes = new List<RadialNode>();
        foreach (var id in included)
        {
            int d = depth[id];
            double r = d * step;
            double a = angle.GetValueOrDefault(id);
            double x = cx + r * Math.Cos(a), y = cy + r * Math.Sin(a);
            nodes.Add(new RadialNode(id, d, x, y, NodeRadius(d), a));
        }

        var graphKeys = new HashSet<string>();
        foreach (var (child, parent) in bfsParent)
            if (inc.Contains(child) && inc.Contains(parent))
                graphKeys.Add(LinkKey(child, parent));
        var edges = new List<RadialEdge>();
        foreach (var l in tree.Links)
            if (inc.Contains(l.A) && inc.Contains(l.B))
                edges.Add(new RadialEdge(l.A, l.B, l.Couple ? RadialEdgeKind.Couple
                    : graphKeys.Contains(LinkKey(l.A, l.B)) ? RadialEdgeKind.Line : RadialEdgeKind.Extra));

        return new RadialModel
        {
            CenterId = centerId,
            All = all,
            ComponentSize = componentSize,
            Shown = included.Count,
            MaxDepth = effectiveDepth,
            OtherPeople = otherPeople,
            OtherComponents = otherComponents,
            Width = width,
            Height = height,
            Cx = cx,
            Cy = cy,
            Step = step,
            Nodes = nodes,
            Edges = edges,
            Depths = depth,
            TreeParent = bfsParent
        };
    }

    public static RadialSelection Select(RadialModel model, int centerId, int selected)
    {
        var path = new HashSet<string>();
        if (selected == 0 || model.CenterId == 0)
            return new RadialSelection(path, false, false);
        if (!model.Depths.ContainsKey(selected))
            return new RadialSelection(path, false, true);
        bool included = model.Nodes.Any(n => n.Id == selected);
        if (!included)
            return new RadialSelection(path, true, false);
        if (selected == centerId)
            return new RadialSelection(path, false, false);
        int current = selected;
        var guard = new HashSet<int> { current };
        while (current != centerId)
        {
            if (!model.TreeParent.TryGetValue(current, out var parent) || !guard.Add(parent)) break;
            path.Add(LinkKey(current, parent));
            current = parent;
        }
        return new RadialSelection(path, false, false);
    }

    public static IReadOnlyList<int> RadialTrail(RadialModel model, int centerId, int selected)
    {
        if (selected == 0 || model.CenterId == 0) return [];
        if (selected == centerId) return [centerId];
        if (!model.Nodes.Any(n => n.Id == selected)) return [];
        var trail = new List<int>();
        var guard = new HashSet<int>();
        int current = selected;
        while (true)
        {
            if (!guard.Add(current)) return [];
            trail.Add(current);
            if (current == centerId) break;
            if (!model.TreeParent.TryGetValue(current, out var parent)) return [];
            current = parent;
        }
        trail.Reverse();
        return trail;
    }

    public static Dictionary<int, int> DescendantCounts(Tree tree)
    {
        var children = tree.Links.Where(l => !l.Couple)
            .GroupBy(l => l.A, l => l.B).ToDictionary(g => g.Key, g => g.Distinct().ToList());
        var result = new Dictionary<int, int>(tree.People.Count);
        foreach (var p in tree.People)
        {
            var seen = new HashSet<int>();
            var stack = new Stack<int>();
            if (children.TryGetValue(p.Id, out var first)) foreach (var c in first) stack.Push(c);
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                if (!seen.Add(u)) continue;
                if (children.TryGetValue(u, out var next)) foreach (var c in next) stack.Push(c);
            }
            result[p.Id] = seen.Count;
        }
        return result;
    }

    sealed class BuildNode
    {
        public int Id;
        public int Depth;
        public int Weight = 1;
        public int Branch;
        public double Start, End;
        public List<BuildNode> Children = [];
    }

    public static SunModel Sun(Tree tree, int rootId, int maxGenerations = SunGenerations, IReadOnlySet<int>? collapsed = null)
    {
        var people = tree.People.ToDictionary(p => p.Id);
        if (!people.TryGetValue(rootId, out _))
            return new SunModel { RootId = rootId };
        maxGenerations = Math.Clamp(maxGenerations, 1, SunGenerations);
        var children = tree.Links.Where(l => !l.Couple && people.ContainsKey(l.A) && people.ContainsKey(l.B))
            .GroupBy(l => l.A).ToDictionary(g => g.Key, g => g.Select(l => l.B).Distinct()
                .OrderBy(id => Year(people[id].Birth) ?? 9999).ThenBy(id => id).ToList());
        var seen = new HashSet<int> { rootId };
        BuildNode Build(int id, int depth)
        {
            var node = new BuildNode { Id = id, Depth = depth };
            if (collapsed is not null && collapsed.Contains(id)) return node;
            if (children.TryGetValue(id, out var cs))
                foreach (var c in cs)
                    if (seen.Add(c)) node.Children.Add(Build(c, depth + 1));
            return node;
        }
        var root = Build(rootId, 0);
        int Weight(BuildNode n)
        {
            int total = 1;
            foreach (var c in n.Children) total += Weight(c);
            n.Weight = total;
            return total;
        }
        Weight(root);
        void Order(BuildNode n)
        {
            n.Children = n.Children.OrderByDescending(c => c.Weight)
                .ThenBy(c => Year(people[c.Id].Birth) ?? 9999).ThenBy(c => c.Id).ToList();
            for (int i = 0; i < n.Children.Count; i++)
            {
                n.Children[i].Branch = n.Depth == 0 ? i : n.Branch;
                Order(n.Children[i]);
            }
        }
        Order(root);
        void Assign(BuildNode n, double a0, double a1)
        {
            n.Start = a0;
            n.End = a1;
            if (n.Children.Count == 0) return;
            double total = n.Children.Sum(c => c.Weight);
            double cur = a0;
            foreach (var c in n.Children)
            {
                double span = (a1 - a0) * c.Weight / total;
                Assign(c, cur, cur + span);
                cur += span;
            }
        }
        Assign(root, -90, 270);
        var nodes = new List<SunNode>();
        int truncated = 0;
        int maxDrawn = 0;
        void Flatten(BuildNode n)
        {
            if (n.Depth > 0)
            {
                if (n.Depth <= maxGenerations)
                {
                    maxDrawn = Math.Max(maxDrawn, n.Depth);
                    nodes.Add(new SunNode(n.Id, n.Depth, n.Start, n.End, n.Branch, n.Weight));
                }
                else truncated++;
            }
            foreach (var c in n.Children) Flatten(c);
        }
        Flatten(root);
        var top = root.Children.OrderBy(c => c.Branch).ToList();
        var largest = top.OrderByDescending(c => c.Weight).ThenBy(c => c.Id).FirstOrDefault();
        int descendants = root.Weight - 1;
        return new SunModel
        {
            RootId = rootId,
            Nodes = nodes,
            Descendants = descendants,
            Generations = maxDrawn,
            DirectChildren = top.Count,
            LeafChildren = top.Count(c => c.Children.Count == 0),
            LargestBranchId = largest?.Id ?? 0,
            LargestBranchCount = largest is null ? 0 : largest.Weight - 1,
            Truncated = truncated
        };
    }

    public static TimelineModel Timeline(Tree tree, int nowYear)
    {
        var rows = tree.People.Select(p => new TimelineRow(p.Id, Year(p.Birth) ?? 0, Year(p.Death)))
            .Where(r => r.BirthYear != 0)
            .OrderBy(r => r.BirthYear).ThenBy(r => r.DeathYear ?? int.MaxValue).ThenBy(r => r.Id)
            .ToList();
        var ages = rows.Where(r => r.DeathYear is int d && d >= r.BirthYear).Select(r => r.DeathYear!.Value - r.BirthYear).ToList();
        var longest = rows.Where(r => r.DeathYear is int d && d >= r.BirthYear)
            .OrderByDescending(r => r.DeathYear!.Value - r.BirthYear).ThenBy(r => r.Id).FirstOrDefault();
        int minYear = rows.Count > 0 ? (rows.Min(r => r.BirthYear) / 10) * 10 : 0;
        int maxSource = rows.Count > 0 ? Math.Max(nowYear, rows.Max(r => r.DeathYear ?? r.BirthYear)) : nowYear;
        int maxYear = Math.Max(((maxSource + 9) / 10) * 10, 2030);
        return new TimelineModel
        {
            Rows = rows,
            TotalPeople = tree.People.Count,
            WithBothDates = rows.Count(r => r.DeathYear != null),
            AverageAge = ages.Count > 0 ? ages.Average() : null,
            AverageAgeCount = ages.Count,
            MinYear = minYear,
            MaxYear = maxYear,
            NowYear = nowYear,
            LongestAge = longest is null ? 0 : longest.DeathYear!.Value - longest.BirthYear,
            LongestId = longest?.Id ?? 0
        };
    }

    public static HashSet<int>? Slice(Tree tree, string key, int anchor)
    {
        if (string.IsNullOrEmpty(key) || key == "all") return null;
        var set = new HashSet<int>();
        HashSet<int> Filter(Func<Person, bool> predicate)
        {
            foreach (var p in tree.People) if (predicate(p)) set.Add(p.Id);
            return set;
        }
        switch (key)
        {
            case "ancestors":
                if (anchor != 0) set.UnionWith(tree.DirectLine(anchor).ancestors);
                return set;
            case "descendants":
                if (anchor != 0) set.UnionWith(tree.DirectLine(anchor).descendants);
                return set;
            case "1900_1950": return Filter(p => Year(p.Birth) is int y && y is >= 1900 and <= 1950);
            case "noyear": return Filter(p => Year(p.Birth) is null);
            case "female": return Filter(p => p.Sex == "Ж");
            case "male": return Filter(p => p.Sex == "М");
            case "dead": return Filter(p => p.Status == "Умер");
            case "nosources": return Filter(p => string.IsNullOrWhiteSpace(p.Sources));
            case "documented": return Filter(p => p.Confidence == "Документ");
            case "nothypothesis": return Filter(p => p.Confidence != "Гипотеза");
            case "hypotheses": return Filter(p => p.Confidence == "Гипотеза");
            case "nophoto": return Filter(p => string.IsNullOrWhiteSpace(p.Photo));
            case "noplace": return Filter(p => string.IsNullOrWhiteSpace(p.Place));
            case "noroots":
                var rooted = tree.Links.Where(l => !l.Couple).Select(l => l.B).ToHashSet();
                return Filter(p => !rooted.Contains(p.Id));
            default: return null;
        }
    }

    public static IReadOnlyList<QualityGap> Quality(Tree tree)
    {
        var ordered = tree.BySurname(false).ToList();
        var parentIds = tree.Links.Where(l => !l.Couple).Select(l => l.B).ToHashSet();
        QualityGap Gap(string key, string title, string hint, Func<Person, bool> predicate) =>
            new(key, title, hint, ordered.Where(predicate).Select(p => p.Id).ToList());
        return
        [
            Gap("noyear", "Без года рождения",
                "Дата не указана или записана текстом без распознаваемого года — человека нельзя разместить на ленте жизни.",
                p => Year(p.Birth) is null),
            Gap("deadnoyear", "Умер(ла), но нет года смерти",
                "Указан статус «Умер», но год смерти отсутствует — на ленте полоса заканчивается пунктиром «†?».",
                p => p.Status == "Умер" && Year(p.Death) is null),
            Gap("nostatus", "Не указан статус",
                "Статус пуст: неясно, жив человек или умер; на ленте это влияет на вид полосы.",
                p => p.Status == ""),
            Gap("notextdate", "Дата рождения без точного дня",
                "Указан только год, период, «около» или текст — точная дата не подтверждена.",
                p => p.Birth != "" && LifeDate.Parse(p.Birth).Mode != Precision.Exact),
            Gap("noplace", "Нет места рождения",
                "Поле места рождения пустое — карта и география семьи неполны.",
                p => string.IsNullOrWhiteSpace(p.Place)),
            Gap("nosources", "Нет источников",
                "Карточка не ссылается ни на документ, ни на устное свидетельство.",
                p => string.IsNullOrWhiteSpace(p.Sources)),
            Gap("nophoto", "Нет фотографии",
                "В карточке нет портрета.",
                p => string.IsNullOrWhiteSpace(p.Photo)),
            Gap("nosex", "Не указан пол",
                "Пол не указан — цвет узла нейтральный, обращения в подсказках обезличены.",
                p => p.Sex == ""),
            Gap("noroots", "Не указаны родители",
                "Возможные корни рода или пропущенное звено: у человека нет входящих родительских связей.",
                p => !parentIds.Contains(p.Id)),
            Gap("hypothesis", "Гипотезы без подтверждения",
                "Уверенность отмечена как «Гипотеза» — связь или человек требуют проверки.",
                p => p.Confidence == "Гипотеза")
        ];
    }

    public static string BranchColor(int branch) => (branch % 4) switch
    {
        0 => "#C2185B",
        1 => "#B26A00",
        2 => "#0E7C86",
        _ => "#3B5BDB"
    };

    public static string SunColor(int branch) => (branch % 8) switch
    {
        0 => "#C2185B",
        1 => "#0E7C86",
        2 => "#B26A00",
        3 => "#3B5BDB",
        4 => "#7A4EAB",
        5 => "#2F855A",
        6 => "#B45309",
        _ => "#6B7280"
    };

    public static string Tint(string hex, double amount)
    {
        int n = int.Parse(hex[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        static int Channel(double v, double t) => (int)Math.Round(255 + (v - 255) * t);
        int r = Channel((n >> 16) & 255, amount);
        int g = Channel((n >> 8) & 255, amount);
        int b = Channel(n & 255, amount);
        return $"#{r:X2}{g:X2}{b:X2}";
    }
}

public static class Svg
{
    public static string Text(string cls, double x, double y, string text, string? attributes = null)
    {
        string extra = string.IsNullOrEmpty(attributes) ? "" : " " + attributes;
        return $"<text class=\"{cls}\" x=\"{N(x)}\" y=\"{N(y)}\"{extra}>{System.Net.WebUtility.HtmlEncode(text)}</text>";
    }

    public static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string N(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    public static (double x, double y) Point(double cx, double cy, double radius, double degrees)
    {
        double a = degrees * Math.PI / 180;
        return (cx + radius * Math.Cos(a), cy + radius * Math.Sin(a));
    }

    public static string Sector(double cx, double cy, double inner, double outer, double start, double end)
    {
        var (x0, y0) = Point(cx, cy, outer, start);
        var (x1, y1) = Point(cx, cy, outer, end);
        var (x2, y2) = Point(cx, cy, inner, end);
        var (x3, y3) = Point(cx, cy, inner, start);
        int large = end - start > 180 ? 1 : 0;
        return $"M{N(x0)} {N(y0)} A{N(outer)} {N(outer)} 0 {large} 1 {N(x1)} {N(y1)} L{N(x2)} {N(y2)} A{N(inner)} {N(inner)} 0 {large} 0 {N(x3)} {N(y3)} Z";
    }
}
