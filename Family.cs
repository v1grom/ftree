namespace Kindred;

public partial record Person
{
    public string SortSurname(bool maiden)
    {
        if(maiden && MaidenName!="") return MaidenName;
        if(Surname!="") return Surname;
        if(MaidenName!="") return MaidenName;
        return Given=="" && Middle=="" ? Name.Split(' ').Last() : "";
    }

    public string ListName(bool maiden)
    {
        var key=SortSurname(maiden);
        if(key=="") return DisplayName();
        var first=Given=="" && Middle=="" && Surname=="" && Name.EndsWith(key,StringComparison.Ordinal)
            ? Name[..^key.Length].Trim() : (Given+" "+Middle).Trim();
        var other=key==Surname ? MaidenName : Surname;
        return (key+" "+first).Trim() + (other=="" || other==key ? "" : $" ({other})");
    }

    public string Given { get; init; } = "";
    public string Surname { get; init; } = "";
    public string Middle { get; init; } = "";
    public string Sex { get; init; } = "";
    public string Status { get; init; } = "";
    public string Photo { get; init; } = "";

    public Person Named(string first, string middle, string last) => this with {
        Given = first, Middle = middle, Surname = last,
        Name = string.Join(" ", new[]{first,middle,last}.Where(x=>x!=""))
    };
    public string Gendered(string male,string female,string unknown) =>
        Sex switch { "М" => male, "Ж" => female, _ => unknown };
    public string Role(Link l,int origin) => l.Couple ? Gendered("Супруг","Супруга","Партнёр")
        : l.A==origin ? Gendered("Сын","Дочь","Ребёнок") : Gendered("Отец","Мать","Родитель");
}

public partial class Tree
{
    public IEnumerable<Person> BySurname(bool maiden) => People
        .OrderBy(p=>p.SortSurname(maiden)=="")
        .ThenBy(p=>p.SortSurname(maiden).Replace('Ё','Е').Replace('ё','е'),StringComparer.OrdinalIgnoreCase)
        .ThenBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).ThenBy(p=>p.Birth);

    public (HashSet<int> ancestors, HashSet<int> descendants) DirectLine(int origin)
    {
        var parents = Links.Where(l => !l.Couple).ToLookup(l => l.B, l => l.A);
        var children = Links.Where(l => !l.Couple).ToLookup(l => l.A, l => l.B);
        return (Reach([origin], parents), Reach([origin], children));
    }

    private static HashSet<int> Reach(IEnumerable<int> roots, ILookup<int, int> edges)
    {
        HashSet<int> result = [];
        var queue = new Queue<int>(roots.SelectMany(id => edges[id]));
        while (queue.TryDequeue(out var id))
            if (result.Add(id))
                foreach (var next in edges[id]) queue.Enqueue(next);
        return result;
    }

    public Dictionary<int, (int x, int y)> ArrangeLine(HashSet<int> ids)
    {
        // The filtered layout is temporary. Keep the saved coordinates on the full tree.
        var branch = new Tree
        {
            Version = Version,
            People = People.Where(p => ids.Contains(p.Id)).Select(p => p with { X = null, Y = null }).ToList(),
            Links = Links.Where(l => ids.Contains(l.A) && ids.Contains(l.B)).ToList()
        };
        return branch.Arrange();
    }

    public HashSet<int> Hidden(HashSet<int> folded)
    {
        var children=Links.Where(l=>!l.Couple).ToLookup(l=>l.A,l=>l.B);
        return Reach(folded, children);
    }

    public (List<int> path,string label) Kin(int start,int end)
    {
        var edges=Links.SelectMany(l=>new[]{(l.A,l.B,'d'),(l.B,l.A,'u')}
            .Select(e=>(from:e.Item1,to:e.Item2,step:l.Couple?'s':e.Item3))).ToLookup(e=>e.from);
        var queue=new Queue<int>();
        queue.Enqueue(start);
        Dictionary<int,(int prev,char step)> visited=new(){[start]=(0,' ')};
        while(queue.TryDequeue(out var id) && id!=end)
            foreach(var e in edges[id])
                if(visited.TryAdd(e.to,(id,e.step))) queue.Enqueue(e.to);
        if(!visited.ContainsKey(end)) return ([],"Нет пути между людьми");
        List<int> path=[];
        var steps=new List<char>();
        for(int i=end;i!=start;i=visited[i].prev){path.Add(i);steps.Add(visited[i].step);}
        path.Add(start);
        path.Reverse();
        steps.Reverse();
        var people=People.ToDictionary(p=>p.Id);
        var target=people[end];
        var g=target.Gendered;
        string chain=string.Join(" → ",path.Skip(1).Select((v,i)=>people[v].Role(
            steps[i]=='u'?new(v,path[i]):new(path[i],v,steps[i]=='s'),path[i])));
        var label=new string(steps.ToArray()) switch {
            "uu"=>g("Дедушка","Бабушка","Дедушка или бабушка"),
            "dd"=>g("Внук","Внучка","Внук или внучка"),
            "uuu"=>g("Прадедушка","Прабабушка","Прадедушка или прабабушка"),
            "ddd"=>g("Правнук","Правнучка","Правнук или правнучка"),
            "ud"=>g("Брат","Сестра","Брат или сестра"),
            "uud"=>g("Дядя","Тётя","Дядя или тётя"),
            "udd"=>g("Племянник","Племянница","Племянник или племянница"),
            "uudd"=>g("Двоюродный брат","Двоюродная сестра","Двоюродный брат или сестра"),
            "uuuddd"=>g("Троюродный брат","Троюродная сестра","Троюродный брат или сестра"),
            "du"=>"Второй родитель",
            _=>chain
        };
        return (path,label);
    }

    public IEnumerable<(int id,string reason)> Issues()
    {
        var people=People.ToDictionary(p=>p.Id);
        var today=DateOnly.FromDateTime(DateTime.Today);
        foreach(var p in People)
        {
            var b=LifeDate.Parse(p.Birth).Bound(false);
            var d=LifeDate.Parse(p.Death).Bound(true);
            if(b>d) yield return (p.Id,"Смерть раньше рождения");
            if(b>today || LifeDate.Parse(p.Death).Bound(false)>today) yield return (p.Id,"Дата в будущем");
            if(p.Status=="Жив" && p.Death!="") yield return (p.Id,"У живого человека указана смерть");
            if(b is {} born && (d ?? today).DayNumber-born.DayNumber>120*365.25 && (d!=null || p.Status=="Жив"))
                yield return (p.Id,"Возраст более 120 лет");
        }
        foreach(var l in Links.Where(x=>!x.Couple))
            if(LifeDate.Parse(people[l.A].Birth).Bound(false)>=LifeDate.Parse(people[l.B].Birth).Bound(true))
                yield return (l.A,"Проверьте возраст родителя и ребёнка — "+people[l.B].Name);
        foreach(var group in People.GroupBy(p=>string.Join(" ",p.Name.Split(' ',StringSplitOptions.RemoveEmptyEntries)).Replace('ё','е').Replace('Ё','Е'),StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))
            foreach(var p in group) yield return (p.Id,"Возможный дубль · "+p.Birth);
    }
}
