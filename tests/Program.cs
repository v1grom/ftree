using Kindred;

Tree tree = new() { Version = 1 };
for (int i = 1; i <= 127; i++)
{
    tree.People.Add(new(i, "Person " + i));
    if (i > 1) tree.Links.Add(new(i / 2, i));
}
var map = tree.Arrange();
if (map.Values.Distinct().Count() != 127 || tree.Links.Any(l => map[l.A].y >= map[l.B].y))
    throw new Exception("Layout");
tree.People[1].X = 777;
foreach (var sample in new[] { tree, Tree.Example() })
    if (Tree.Read(sample.Json()).Json() != sample.Json()) throw new Exception("Roundtrip");
foreach (var link in new Link[] { new(127, 1), new(1, 2), new(2, 1, true), new(1, 1), new(1, 128) })
{
    var invalid = Tree.Read(tree.Json());
    invalid.Links.Add(link);
    try { Tree.Read(invalid.Json()); throw new Exception("Accepted " + link); }
    catch (InvalidDataException) { }
}
Console.WriteLine("OK: 127 people, JSON roundtrip, invalid links");

void Reject(string json, string label)
{
    try { Tree.Read(json); throw new Exception("Accepted " + label); }
    catch (InvalidDataException) { }
}
Reject("""{"Version":1,"Name":"T","People":null,"Links":[]}""", "null people");
Reject("""{"Version":1,"Name":"T","People":[null],"Links":[]}""", "null person");
Reject("""{"Version":1,"Name":"T","People":[{"Id":1,"Name":"A"},{"Id":2,"Name":"B"}],"Links":[{"A":1,"B":2,"Couple":true,"Marriage":{"Title":null,"Date":null,"Place":null}}]}""", "null marriage");
Reject("""{"Version":1,"Name":"T","People":[{"Id":1,"Name":"A","Photo":"data:image/jpeg;base64,AAA!"}],"Links":[]}""", "invalid photo");
Reject("{\"Version\":1,\"Name\":\"T\",\"People\":[{\"Id\":1,\"Name\":\"A\",\"Photo\":\"data:image/jpeg;base64," + new string('A', 262144) + "\"}],\"Links\":[]}", "oversized photo");
Reject("{\"Version\":1,\"Name\":\"T\",\"People\":[{\"Id\":1,\"Name\":\"A\",\"Notes\":\"" + new string('x', 200001) + "\"}],\"Links\":[]}", "oversized notes");
Reject("{\"Version\":1,\"Name\":\"T\",\"People\":[{\"Id\":1,\"Name\":\"A\",\"Events\":[" + string.Join(",", Enumerable.Repeat("{\"Title\":\"E\"}", 501)) + "]}],\"Links\":[]}", "too many events");
var validPhoto = Tree.Read("""{"Version":1,"Name":"T","People":[{"Id":1,"Name":"A","Photo":"data:image/jpeg;base64,AAAA"}],"Links":[]}""");
if (validPhoto.People.Count != 1) throw new Exception("Valid photo rejected");
Console.WriteLine("OK: untrusted JSON validation");

var old = Tree.Read("""{"Version":1,"People":[{"Id":1,"Name":"Анна","Birth":"около 1910 года","Death":"","Place":"","Notes":"Архив"}]}""");
var anna = old.People.Single();
if (anna.MaidenName != "" || LifeDate.Parse(anna.Birth).Format() != "около 1910 года")
    throw new Exception("Legacy data");
old.People[0] = anna with { MaidenName = "Лебедева", DeathPlace = "Тула", Sources = "Книга 2" };
var restored = Tree.Read(old.Json()).People.Single();
if (restored with { Events = old.People[0].Events } != old.People[0] || !restored.Events.SequenceEqual(old.People[0].Events) || !restored.Matches("анна ЛЕБЕДЕВА") || !restored.Matches("Тула"))
    throw new Exception("Person fields and search");

foreach (var value in new[] { "", "29.02.2000", "1900", "около 1890", "до 1902", "после 1920", "1920–1924", "летом" })
    if (LifeDate.Parse(value).Format() != value) throw new Exception("Date roundtrip " + value);
if (LifeDate.Parse("1900-02-29").Mode != Precision.Text ||
    LifeDate.Parse("2000-02-29").Format() != "29.02.2000" ||
    LifeDate.Parse("1980–1950").Mode != Precision.Text ||
    LifeDate.Parse("около 1900").Format(true) != "≈1900")
    throw new Exception("Date formats");
var today = new DateOnly(2024, 5, 1);
if (LifeDate.Summary("02.05.2002", "", today) != "На сегодня · 21 год" ||
    LifeDate.Summary("02.05.2002", "02.05.2013", today) != "На дату смерти · 11 лет" ||
    LifeDate.Summary("1900", "1920", today) != "" ||
    !LifeDate.Summary("1920–1930", "до 1920", today).StartsWith("Проверьте"))
    throw new Exception("Age and chronology");
Console.WriteLine("OK: legacy JSON, maiden name, search, dates, age");

var family = Tree.Example();
if (!family.Hidden([5]).SetEquals([7,8,9]) || family.Kin(7,8).label!="Брат" ||
    family.Kin(1,9).label!="Внучка" || family.Kin(5,6).label!="Супруга" ||
    family.Kin(7,3).path.Count!=3 || family.Issues().Any())
    throw new Exception("Family");
family.People.Add(new Person(10,"Анна Орлова","2020","1900"));
if(family.Kin(1,10).path.Count!=0 || family.Issues().Count()!=3)
    throw new Exception("Issues");
Console.WriteLine("OK: kinship, branches, duplicate and dates");

var direct = family.DirectLine(5);
if (!direct.ancestors.SetEquals([1,2]) || !direct.descendants.SetEquals([7,8,9]))
    throw new Exception("Direct relatives must exclude partners and in-laws");
if (!family.DirectLine(7).ancestors.SetEquals([1,2,3,4,5,6]) ||
    !family.DirectLine(1).descendants.SetEquals([5,7,8,9]) ||
    family.DirectLine(10).ancestors.Count != 0 || family.DirectLine(10).descendants.Count != 0)
    throw new Exception("Line direction");
var shared = Tree.Example();
shared.People.Add(new Person(10, "Shared"));
shared.Links.AddRange([new(10,1),new(10,3)]);
if (shared.DirectLine(7).ancestors.Count != 7 || shared.DirectLine(10).descendants.Count != 7)
    throw new Exception("Shared ancestors");
shared.People[4].X = 1200;
var original = shared.Json();
var compact = shared.ArrangeLine([1,2,5,7,8,9]);
if (compact.Count != 6 || compact[5].x != 0 || compact[5].y >= compact[7].y ||
    compact.Values.Distinct().Count() != 6 || shared.Json() != original)
    throw new Exception("Temporary branch layout");
Console.WriteLine("OK: direct line, shared ancestors and non-destructive layout");

var demo = Tree.Example();
demo.People[0] = demo.People[0] with {Events=[new("Переезд","около 1960","Тверь")],Birth="02.03.1932",Death="01.03.2007"};
var restoredDemo = Tree.Read(demo.Json());
if(restoredDemo.Generations()!=3 || restoredDemo.People[0].Lifetime()!=74 ||
   restoredDemo.Timeline()[4].Event.Title!="Переезд" || restoredDemo.Timeline().Count!=14)
    throw new Exception("Chronicle");
if(Entry.Locate("Тверь @ 56.86, 35.89",new())!=(35.89,56.86) ||
    Entry.Locate("X @ 91,0",new())!=null || Entry.Locate("г. Тверь",new(){["Тверь"]=[35,56]})!=(35,56))
    throw new Exception("Location");
Console.WriteLine("OK: events, statistics, map");

var fixture=Gedcom.Read("""
0 HEAD
0 @A@ INDI
1 NAME Анна /Орлова (Иванова)/
2 GIVN Анна
2 SURN Иванова
2 _MARNM Орлова
1 SEX F
1 BIRT
2 DATE ABT 1910
0 @B@ INDI
1 NAME Иван /Орлов/
1 SEX M
0 @C@ INDI
1 NAME Мария /Орлова/
0 @F@ FAM
1 HUSB @B@
1 WIFE @A@
1 MARR
2 DATE 1 MAY 1930
1 CHIL @C@
0 TRLR
""","Test");
if(fixture.People[0].MaidenName!="Иванова" || fixture.People[0].Surname!="Орлова" ||
    fixture.Links.Count!=3 || fixture.Links[0].Marriage?.Date!="01.05.1930") throw new Exception("GEDCOM import");

var many = new System.Text.StringBuilder("0 HEAD\n");
for (int i = 0; i < 3001; i++) many.Append($"0 @I{i}@ INDI\n1 NAME P{i}\n");
many.Append("0 TRLR\n");
try { Gedcom.Read(many.ToString(), "Test"); throw new Exception("Accepted oversized GEDCOM"); }
catch (InvalidDataException) { }
var longGedcom = new System.Text.StringBuilder("0 HEAD\n");
for (int i = 0; i < 200001; i++) longGedcom.Append("1 NOTE x\n");
longGedcom.Append("0 TRLR\n");
try { Gedcom.Read(longGedcom.ToString(), "Test"); throw new Exception("Accepted oversized GEDCOM lines"); }
catch (InvalidDataException) { }
Console.WriteLine("OK: GEDCOM limits");
var uneven = new Tree {Version=1, People=Enumerable.Range(1,6).Select(i=>new Person(i,"Person "+i)).ToList(),
    Links=[new(1,2),new(2,3),new(3,4,true),new(3,5),new(4,5),new(6,4)]};
var layout=uneven.Arrange();
if(layout[3].y!=layout[4].y || layout[6].y!=layout[2].y || Math.Abs(layout[3].x-layout[4].x)!=228 ||
    layout[5].x!=(layout[3].x+layout[4].x)/2) throw new Exception("Uneven ancestry");
var listing = new Tree {People=[new Person(1,"").Named("Анна","","Яровая") with {MaidenName="Абрамова"},
    new Person(2,"").Named("Борис","","Котов")]};
if(listing.BySurname(false).First().Id!=2 || listing.BySurname(true).First().Id!=1)
    throw new Exception("Surname order");
foreach(var source in new[]{demo,fixture}.Concat(args.Select(path=>Gedcom.Read(File.ReadAllText(path),"Test")))){
    var points=source.Arrange();
    Console.WriteLine($"Layout: {points.Values.Distinct().Count()} distinct, {source.Links.Count(l=>l.Couple ? points[l.A].y!=points[l.B].y : points[l.B].y-points[l.A].y!=168)} generation gaps, width {points.Values.Max(a=>a.x)-points.Values.Min(a=>a.x)}");
    var exported=Gedcom.Write(source);
    var copy=Gedcom.Read(exported,"Test");
    Console.WriteLine($"GEDCOM: {copy.People.Count} people, {copy.Links.Count} links, {copy.Links.Count(l=>l.Marriage!=null)} marriages");
    if(copy.People.Count!=source.People.Count || !copy.Links.ToHashSet().SetEquals(source.Links) ||
        !copy.People.Zip(source.People).All(pair=>pair.First.Name==pair.Second.Name && pair.First.MaidenName==pair.Second.MaidenName &&
            pair.First.Birth==pair.Second.Birth && pair.First.Death==pair.Second.Death && pair.First.Events.SequenceEqual(pair.Second.Events)))
        throw new Exception("GEDCOM roundtrip");
}
