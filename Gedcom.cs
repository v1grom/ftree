using System.Globalization;
using System.Text;

namespace Kindred;

public static class Gedcom
{
    const int MaxLines = 200_000;
    const int MaxLineLength = 200_000;
    const int MaxPeople = 3000;
    const int MaxLinks = 12_000;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string ReadDate(string s)
    {
        if (DateOnly.TryParseExact(s, "d MMM yyyy", Inv, DateTimeStyles.None, out var day))
            return day.ToString("dd.MM.yyyy", Inv);
        var parts=s.Split(' ');
        if(parts.Length==4 && parts[0]=="BET" && parts[2]=="AND") return parts[1]+"–"+parts[3];
        if(parts.Length==2 && LifeDate.IsYear(parts[1]))
            return parts[0] switch {"ABT"=>"около ","BEF"=>"до ","AFT"=>"после ",_=>parts[0]+" "} + parts[1];
        return s;
    }

    static string WriteDate(string s)
    {
        var date=LifeDate.Parse(s);
        return date.Mode switch {
            Precision.Exact when s!="" => date.Bound(false)!.Value.ToString("d MMM yyyy",Inv).ToUpperInvariant(),
            Precision.Around => "ABT "+date.Start,
            Precision.Before => "BEF "+date.Start,
            Precision.After => "AFT "+date.Start,
            Precision.Range => $"BET {date.Start} AND {date.End}",
            _=>s
        };
    }

    sealed class Node(string tag,string value)
    {
        public string Tag=tag, Value=value;
        public List<Node> Children=[];
        public IEnumerable<Node> All(string key)=>Children.Where(n=>n.Tag==key);
        public Node? Get(string key)=>All(key).FirstOrDefault();
        public string Text(string key)=>Get(key)?.Value??"";
        public Milestone Event(string title)
        {
            var place=Text("PLAC");
            if(Get("PLAC")?.Get("MAP") is {} map){
                string Coord(string s)=>s.Length<2?"":(s[0] is 'S' or 'W'?"-":"")+s[1..];
                var lat=Coord(map.Text("LATI"));
                var lon=Coord(map.Text("LONG"));
                if(lat!="" && lon!="") place+=$" @ {lat}, {lon}";
            }
            return new(title,ReadDate(Text("DATE")),place);
        }
    }

    public static Tree Read(string text,string name)
    {
        Node root=new("","");
        List<Node> stack=[root];
        using var reader=new StringReader(text);
        int lineCount=0;
        string? line;
        while((line=reader.ReadLine())!=null){
            if(string.IsNullOrWhiteSpace(line)) continue;
            if(++lineCount>MaxLines || line.Length>MaxLineLength) throw new InvalidDataException();
            var parts=line.Trim().Split(' ',3,StringSplitOptions.RemoveEmptyEntries);
            var depth=int.Parse(parts[0],Inv);
            if(depth<0 || depth>=stack.Count || parts.Length<2) throw new InvalidDataException();
            var value=parts.Length==3?parts[2]:"";
            var node=parts[1].StartsWith('@')?new Node(value,parts[1]):new Node(parts[1],value);
            stack.RemoveRange(depth+1,stack.Count-depth-1);
            stack[^1].Children.Add(node);
            stack.Add(node);
        }
        if(root.Get("HEAD")==null || root.Get("TRLR")==null) throw new InvalidDataException();
        Tree tree=new(){Version=1,Name=name};
        Dictionary<string,int> ids=[];
        void AddLink(Link link){
            if(tree.Links.Count>=MaxLinks) throw new InvalidDataException();
            tree.Links.Add(link);
        }
        foreach(var record in root.All("INDI")){
            if(ids.Count>=MaxPeople) throw new InvalidDataException();
            var id=ids.Count+1;
            ids.Add(record.Value,id);
            var n=record.Get("NAME")??new Node("","");
            var raw=n.Value.Split('/');
            var given=n.Text("GIVN");
            if(given=="") given=raw[0].Trim();
            var tokens=given.Split(' ',2);
            var surname=n.Text("_MARNM");
            var maiden=n.Text("_MAIDEN");
            var birthName=n.Text("SURN");
            if(maiden!="" || surname!="" || record.Text("SEX")=="F" && raw.Length>1 && raw[1].Contains('(')){
                if(maiden=="" && birthName!=surname) maiden=birthName;
            }else surname=birthName!=""?birthName:raw.ElementAtOrDefault(1)?.Trim()??"";
            var birth=record.Get("BIRT")?.Event("");
            var death=record.Get("DEAT")?.Event("");
            var note=record.Get("NOTE");
            var p=new Person(id,"",birth?.Date??"",death?.Date??"",birth?.Place??"",
                note==null?"":string.Join("\n",new[]{note.Value}.Concat(note.All("CONT").Select(c=>c.Value)))){
                MaidenName=maiden, DeathPlace=death?.Place??"",
                Sex=record.Text("SEX") switch {"M"=>"М","F"=>"Ж",_=>""},
                Status=death!=null?"Умер":record.Text("_LIVING")=="Y"?"Жив":"",
                Events=record.All("EVEN").Select(e=>e.Event(e.Text("TYPE"))).ToArray(),
                Sources=record.Text("_SOURCES")
            }.Named(tokens[0],tokens.ElementAtOrDefault(1)??"",surname);
            tree.People.Add(p.Name==""?p with {Name="?"}:p);
        }
        foreach(var fam in root.All("FAM")){
            var parents=fam.Children.Where(c=>c.Tag is "HUSB" or "WIFE").Select(c=>ids[c.Value]).ToArray();
            if(parents.Length==2) AddLink(new(parents[0],parents[1],true){Marriage=fam.Get("MARR")?.Event("Брак")});
            foreach(var child in fam.All("CHIL"))
                foreach(var parent in parents) AddLink(new(parent,ids[child.Value]));
        }
        if(tree.People.Count==0 && root.Get("FAM")!=null) throw new InvalidDataException();
        tree.Arrange();
        return tree;
    }

    public static string Write(Tree tree)
    {
        StringBuilder output=new();
        void Line(string s)=>output.Append(s.Replace('\r',' ').Replace('\n',' ')).Append("\r\n");
        void Field(string key,string value){if(value!="") Line(key+" "+value);}
        void Event(string tag,string date,string place){
            Line("1 "+tag+(date=="" && place==""?" Y":""));
            Field("2 DATE",WriteDate(date));
            if(place=="") return;
            if(place.Contains('@') && Entry.Locate(place,new()) is {} pt){
                Line("2 PLAC "+place.Split('@')[0].Trim());
                Line("3 MAP");
                Line("4 LATI "+(pt.y<0?"S":"N")+Math.Abs(pt.y).ToString(Inv));
                Line("4 LONG "+(pt.x<0?"W":"E")+Math.Abs(pt.x).ToString(Inv));
            }else Line("2 PLAC "+place);
        }
        foreach(var s in new[]{"0 HEAD","1 SOUR Kindred","1 SUBM @S1@","1 GEDC","2 VERS 5.5.1","2 FORM LINEAGE-LINKED","1 CHAR UTF-8","0 @S1@ SUBM","1 NAME Kindred"}) Line(s);
        var parents=tree.Links.Where(l=>!l.Couple).ToLookup(l=>l.B,l=>l.A);
        var families=tree.Links.Where(l=>l.Couple).Select(l=>(pair:l,children:new List<int>())).ToList();
        foreach(var child in parents){
            var remaining=child.ToHashSet();
            foreach(var f in families.Where(f=>f.pair.Couple)){
                if(!remaining.Contains(f.pair.A)||!remaining.Contains(f.pair.B)) continue;
                f.children.Add(child.Key);
                remaining.Remove(f.pair.A); remaining.Remove(f.pair.B);
            }
            foreach(var id in remaining){
                var existing=families.FindIndex(f=>f.pair.A==id && !f.pair.Couple);
                if(existing<0) families.Add((new Link(id,0),[child.Key]));
                else families[existing].children.Add(child.Key);
            }
        }
        var people=tree.People.ToDictionary(p=>p.Id);
        foreach(var p in tree.People){
            Line($"0 @I{p.Id}@ INDI");
            var given=p.Given+" "+p.Middle;
            if(p.Given=="" && p.Middle=="" && p.Surname=="") given=p.Name;
            var last=p.MaidenName!=""?p.MaidenName:p.Surname;
            Line($"1 NAME {given.Trim()} /{last}/");
            Field("2 GIVN",given.Trim());
            Field("2 SURN",last);
            Field("2 _MAIDEN",p.MaidenName);
            if(p.MaidenName!="" || p.Sex=="Ж") Field("2 _MARNM",p.Surname);
            Line("1 SEX "+p.Gendered("M","F","U"));
            if(p.Status=="Жив") Line("1 _LIVING Y");
            if(p.Birth!=""||p.Place!="") Event("BIRT",p.Birth,p.Place);
            if(p.Death!=""||p.DeathPlace!=""||p.Status=="Умер") Event("DEAT",p.Death,p.DeathPlace);
            foreach(var e in p.Events){Event("EVEN",e.Date,e.Place);Field("2 TYPE",e.Title);}
            if(p.Notes!=""){
                var lines=p.Notes.ReplaceLineEndings("\n").Split('\n');
                Line("1 NOTE "+lines[0]);
                foreach(var line in lines.Skip(1)) Line("2 CONT "+line);
            }
            Field("1 _SOURCES",p.Sources);
            for(int i=0;i<families.Count;i++){
                var (pair,kids)=families[i];
                if(pair.A==p.Id || pair.B==p.Id) Line($"1 FAMS @F{i+1}@");
                if(kids.Contains(p.Id)) Line($"1 FAMC @F{i+1}@");
            }
        }
        for(int i=0;i<families.Count;i++){
            var (pair,kids)=families[i];
            Line($"0 @F{i+1}@ FAM");
            var (a,b)=(pair.A,pair.B);
            if(people[a].Sex=="Ж" || b!=0 && people[b].Sex=="М") (a,b)=(b,a);
            if(a!=0) Line($"1 HUSB @I{a}@");
            if(b!=0) Line($"1 WIFE @I{b}@");
            if(pair.Marriage is {} m) Event("MARR",m.Date,m.Place);
            foreach(var child in kids) Line($"1 CHIL @I{child}@");
        }
        Line("0 TRLR");
        return output.ToString();
    }
}
