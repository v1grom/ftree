using System.Text.Json;

namespace Kindred;

public partial record Person(int Id, string Name, string Birth = "", string Death = "", string Place = "", string Notes = "")
{
    public string MaidenName { get; init; } = "";
    public string DeathPlace { get; init; } = "";
    public string Sources { get; init; } = "";
    public string Confidence { get; init; } = "";
    public string DisplayName() => MaidenName == "" ? Name : $"{Name} (урожд. {MaidenName})";
    public bool Matches(string query)
    {
        var fields = $"{Name} {MaidenName} {Place} {DeathPlace} {Birth} {Death}";
        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => fields.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    public int? X { get; set; }
    public int? Y { get; set; }
}
public record Link(int A, int B, bool Couple = false) { public Milestone? Marriage { get; init; } }
public record ResearchTask(int Id, string Title, string Note = "")
{
    public int PersonId { get; init; }
    public string Place { get; init; } = "";
    public bool Done { get; init; }
}
public partial class Tree
{
    const int MaxLabelLength = 1000;
    const int MaxLongTextLength = 200_000;
    const int MaxEvents = 500;
    const int MaxPhotoLength = 262_144;
    const int MaxJsonLength = 128 * 1024 * 1024;
    const string PhotoPrefix = "data:image/jpeg;base64,";

    public int? HomeId { get; set; }
    public int Version { get; set; }
    public string Name { get; set; } = "Моё древо";
    public List<Person> People { get; set; } = [];
    public List<Link> Links { get; set; } = [];
    public List<ResearchTask> Tasks { get; set; } = [];

    public static Tree Example() => new()
    {
        Version = 1,
        Name = "Семья Орловых",
        People = [
            new(1,"Николай Орлов","1932","2007","Тверь") { Given = "Николай", Surname = "Орлов", Sex = "М", Status = "Умер" },
            new(2,"Вера Орлова","1936","2018","Тверь") { Given = "Вера", Surname = "Орлова", Sex = "Ж", Status = "Умер" },
            new(3,"Лев Соколов","1934","2009","Казань") { Given = "Лев", Surname = "Соколов", Sex = "М", Status = "Умер" },
            new(4,"Зоя Соколова","1938","2021","Казань") { Given = "Зоя", Surname = "Соколова", Sex = "Ж", Status = "Умер" },
            new(5,"Андрей Орлов","1962","","Тверь","Собирает семейный архив. В 1985 году переехал в Москву.") { Given = "Андрей", Surname = "Орлов", Sex = "М" },
            new(6,"Ирина Орлова","1965","","Казань") { Given = "Ирина", Surname = "Орлова", Sex = "Ж", MaidenName = "Соколова" },
            new(7,"Анна Орлова","1988","","Москва") { Given = "Анна", Surname = "Орлова", Sex = "Ж" },
            new(8,"Павел Орлов","1991","","Москва") { Given = "Павел", Surname = "Орлов", Sex = "М" },
            new(9,"Дарья Орлова","1997","","Москва") { Given = "Дарья", Surname = "Орлова", Sex = "Ж" }],
        Links = [new(1,2,true),new(3,4,true),new(5,6,true),new(1,5),new(2,5),new(3,6),new(4,6),
               new(5,7),new(6,7),new(5,8),new(6,8),new(5,9),new(6,9)]
    };
    public string Json() => JsonSerializer.Serialize(this);
    static bool ValidPhoto(string photo)
    {
        if (photo == "") return true;
        if (!photo.StartsWith(PhotoPrefix, StringComparison.Ordinal) || photo.Length > MaxPhotoLength) return false;
        var data = photo.AsSpan(PhotoPrefix.Length);
        if (data.IsEmpty) return false;
        var buffer = new byte[(data.Length * 3 + 3) / 4];
        return Convert.TryFromBase64Chars(data, buffer, out int written) && written > 0;
    }

    public static Tree Read(string json)
    {
        if (json is null || json.Length > MaxJsonLength) throw new InvalidDataException();
        var t = JsonSerializer.Deserialize<Tree>(json) ?? throw new InvalidDataException();
        t.Arrange();
        if (!t.People.Any(p => p.Id == t.HomeId)) t.HomeId = null;
        if (t.People.Any(p => !ValidPhoto(p.Photo))) throw new InvalidDataException("Некорректная карточка.");
        return t;
    }

    public Dictionary<int, (int x, int y)> Arrange()
    {
        if (Version != 1 || string.IsNullOrWhiteSpace(Name) || Name.Length > MaxLabelLength ||
            People == null || Links == null || People.Count > 3000 || Links.Count > 12000)
            throw new InvalidDataException("Проверьте версию файла, название и размер дерева.");
        if (People.Any(p => p is null)) throw new InvalidDataException("Некорректная карточка.");
        if (Links.Any(l => l is null)) throw new InvalidDataException("Проверьте связи. Между двумя людьми уже может быть связь.");
        if (People.Select(p => p.Id).Distinct().Count() != People.Count)
            throw new InvalidDataException("Некорректная карточка.");
        var levels = People.ToDictionary(p => p.Id, p => 0);
        foreach (var p in People)
            if (p.Id is < 1 or > 1000000000 || string.IsNullOrWhiteSpace(p.Name) ||
               p.Name.Length > MaxLabelLength ||
               p.Birth == null || p.Birth.Length > MaxLabelLength ||
               p.Death == null || p.Death.Length > MaxLabelLength ||
               p.Place == null || p.Place.Length > MaxLabelLength ||
               p.Notes == null || p.Notes.Length > MaxLongTextLength ||
               p.Events == null || p.Events.Length > MaxEvents ||
               p.Events.Any(e => e is null || e.Title == null || e.Date == null || e.Place == null ||
                   e.Title.Length > MaxLabelLength || e.Date.Length > MaxLabelLength || e.Place.Length > MaxLabelLength) ||
               p.Photo == null || p.Photo.Length > MaxPhotoLength ||
               (p.Photo != "" && !p.Photo.StartsWith(PhotoPrefix, StringComparison.Ordinal)) ||
               p.Given == null || p.Given.Length > MaxLabelLength ||
               p.Middle == null || p.Middle.Length > MaxLabelLength ||
               p.Surname == null || p.Surname.Length > MaxLabelLength ||
               p.Status == null || p.Status.Length > MaxLabelLength ||
               p.Sex == null || p.Sex.Length > MaxLabelLength ||
               p.MaidenName == null || p.MaidenName.Length > MaxLabelLength ||
               p.DeathPlace == null || p.DeathPlace.Length > MaxLabelLength ||
               p.Sources == null || p.Sources.Length > MaxLongTextLength ||
               p.Confidence == null || p.Confidence.Length > MaxLabelLength ||
               p.X is < -1000000 or > 1000000 || p.Y is < -1000000 or > 1000000)
                throw new InvalidDataException("Некорректная карточка.");
        var seen = new HashSet<(int, int)>();
        foreach (var l in Links)
            if (l.A == l.B || !levels.ContainsKey(l.A) || !levels.ContainsKey(l.B) ||
               !seen.Add((Math.Min(l.A, l.B), Math.Max(l.A, l.B))) ||
               (l.Marriage is { } marriage && (marriage.Title is null || marriage.Date is null || marriage.Place is null ||
                   marriage.Title.Length > MaxLabelLength || marriage.Date.Length > MaxLabelLength || marriage.Place.Length > MaxLabelLength)))
                throw new InvalidDataException("Проверьте связи. Между двумя людьми уже может быть связь.");
        if (Tasks == null || Tasks.Count > 1000 ||
            Tasks.Any(x => x is null || x.Id is < 1 or > 1000000000 || string.IsNullOrWhiteSpace(x.Title) ||
                x.Title.Length > MaxLabelLength || x.Note is null || x.Note.Length > MaxLongTextLength ||
                x.Place is null || x.Place.Length > MaxLabelLength || (x.PersonId != 0 && !levels.ContainsKey(x.PersonId))) ||
            Tasks.Select(x => x.Id).Distinct().Count() != Tasks.Count)
            throw new InvalidDataException("Проверьте список задач.");

        // Longest parent path. An extra relaxation implies an ancestry cycle.
        var parents = Links.Where(l => !l.Couple).ToArray();
        for (int i = 0; i <= People.Count; i++)
        {
            bool changed = false;
            foreach (var l in parents)
                if (levels[l.B] <= levels[l.A])
                {
                    levels[l.B] = levels[l.A] + 1;
                    changed = true;
                }
            if (!changed) break;
            if (i == People.Count) throw new InvalidDataException("Человек не может быть собственным предком.");
        }
        return Layout(levels);
    }

    // Propagate relative generations in both directions. If a component has
    // incompatible generation distances, keep its validated topological ranks.
    Dictionary<int,(int x,int y)> Layout(Dictionary<int,int> ranks)
    {
        var edges = Links.SelectMany(l => new[] {
            (from:l.A, to:l.B, delta:l.Couple ? 0 : 1),
            (from:l.B, to:l.A, delta:l.Couple ? 0 : -1)
        }).ToLookup(e => e.from);
        var visited = new HashSet<int>();
        foreach (var id in ranks.Keys.ToArray())
        {
            if (!visited.Add(id)) continue;
            var component = new Dictionary<int,int> { [id]=0 };
            var queue = new Queue<int>();
            queue.Enqueue(id);
            bool consistent = true;
            while (queue.TryDequeue(out var a))
                foreach (var e in edges[a])
                {
                    int level = component[a] + e.delta;
                    if (visited.Add(e.to)) { component[e.to]=level; queue.Enqueue(e.to); }
                    else if (component[e.to]!=level) consistent=false;
                }
            if (!consistent) continue;
            int min = component.Values.Min();
            foreach (var (member,rank) in component) ranks[member]=rank-min;
        }

        // Treat partners as one block. Sweep from children to parents and back,
        // packing blocks around their relatives without overlapping neighbours.
        var rows = new SortedDictionary<int,List<List<int>>>();
        visited.Clear();
        foreach (var p in People)
        {
            if (!visited.Add(p.Id)) continue;
            var block = new List<int>{p.Id};
            for (int i=0;i<block.Count;i++)
                foreach (var e in edges[block[i]])
                    if (e.delta==0 && ranks[e.to]==ranks[p.Id] && visited.Add(e.to)) block.Add(e.to);
            if (!rows.TryGetValue(ranks[p.Id],out var row)) rows[ranks[p.Id]]=row=[];
            row.Add(block);
        }

        var x = People.ToDictionary(p=>p.Id,p=>0);
        const int pitch=228;
        void Pack(List<List<int>> row,int direction)
        {
            double? Anchor(int id)
            {
                var points=edges[id].Where(e=>e.delta==direction).Select(e=>(double?)x[e.to]);
                return points.Average();
            }
            var blocks=row.Select(ids=>{
                if(ids.Count==2 && Anchor(ids[0])>Anchor(ids[1])) ids.Reverse();
                var center=ids.Select(Anchor).Average() ?? ids.Average(i=>x[i]);
                return (ids,center);
            }).OrderBy(b=>b.center).ToList();
            // Pool adjacent violations after subtracting the required spacing.
            var pools=new List<(int first,double sum,int count)>();
            int offset=0;
            for(int i=0;i<blocks.Count;i++){
                var (ids,center)=blocks[i];
                var pool=(first:i,sum:center-offset-(ids.Count-1)*114,count:1);
                offset+=ids.Count*pitch;
                while(pools.Count>0 && pools[^1].sum/pools[^1].count>pool.sum/pool.count){
                    var prev=pools[^1]; pools.RemoveAt(pools.Count-1);
                    pool=(prev.first,prev.sum+pool.sum,prev.count+pool.count);
                }
                pools.Add(pool);
            }
            offset=0;
            foreach(var pool in pools)
                for(int i=pool.first;i<pool.first+pool.count;i++)
                    foreach(var id in blocks[i].ids){
                        x[id]=(int)Math.Round(pool.sum/pool.count)+offset;
                        offset+=pitch;
                    }
        }
        for(int pass=0;pass<4;pass++){
            foreach(var row in rows.Values.Reverse()) Pack(row,1);
            foreach(var row in rows.Values) Pack(row,-1);
        }
        return People.ToDictionary(p=>p.Id,p=>(p.X??x[p.Id],p.Y??ranks[p.Id]*168));
    }
}
