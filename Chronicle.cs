using System.Globalization;
namespace Kindred;

public record Milestone(string Title, string Date="", string Place="");
public partial record Person
{
    public Milestone[] Events {get;init;} = [];
    public IEnumerable<Milestone> History()
    {
        if(Birth!="" || Place!="") yield return new("Рождение", Birth, Place);
        foreach(var item in Events) yield return item;
        if(Death!="" || DeathPlace!="" || Status=="Умер") yield return new("Смерть", Death, DeathPlace);
    }
    public int? Lifetime()
    {
        var b=LifeDate.Parse(Birth);
        var d=LifeDate.Parse(Death);
        if(b.Mode!=Precision.Exact || d.Mode!=Precision.Exact ||
            b.Bound(false) is not {} start || d.Bound(false) is not {} end || end<start) return null;
        int years=end.Year-start.Year;
        return start.AddYears(years)>end ? years-1 : years;
    }
}

public record Entry(Person Owner,Milestone Event)
{
    public LifeDate When {get;}=LifeDate.Parse(Event.Date);
    public int? Year => When.Mode==Precision.Text || When.Start=="" ? null : int.Parse(When.Start[..4]);
    public DateOnly? SortDate => Year is int y ? When.Mode==Precision.Exact ? When.Bound(false) : new DateOnly(y,1,1) : null;

    public static (double x,double y)? Locate(string place, Dictionary<string,double[]> cities)
    {
        var parts=place.Split('@',StringSplitOptions.TrimEntries);
        if(parts.Length==2){
            var pair=parts[1].Split(',');
            if(pair.Length==2 && double.TryParse(pair[0],CultureInfo.InvariantCulture,out var lat)
                && double.TryParse(pair[1],CultureInfo.InvariantCulture,out var lon)
                && lat is >=-90 and <=90 && lon is >=-180 and <=180) return (lon,lat);
            return null;
        }
        var city=parts[0].Split(',')[0].Trim();
        if(city.StartsWith("г.",StringComparison.OrdinalIgnoreCase)) city=city[2..].Trim();
        return cities.TryGetValue(city,out var point) ? (point[0],point[1]) : null;
    }
}

public partial class Tree
{
    public List<Entry> Timeline() => People.SelectMany(p=>p.History().Select(e=>new Entry(p,e)))
        .OrderBy(e=>e.SortDate==null).ThenBy(e=>e.SortDate).ThenBy(e=>e.When.Mode==Precision.Before?0:1).ToList();

    public int Generations()
    {
        var parents=Links.Where(l=>!l.Couple).ToLookup(l=>l.A,l=>l.B);
        var count=People.ToDictionary(p=>p.Id,p=>0);
        foreach(var l in Links.Where(l=>!l.Couple)) count[l.B]++;
        var queue=new Queue<int>(count.Keys.Where(i=>count[i]==0));
        int levels=0;
        while(queue.Count>0){
            levels++;
            for(int n=queue.Count;n>0;n--)
                foreach(var child in parents[queue.Dequeue()])
                    if(--count[child]==0) queue.Enqueue(child);
        }
        return levels;
    }
}
