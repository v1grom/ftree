using System.Globalization;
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
var rooted = Tree.Example();
var approximate = LifeDate.Parse("около 2021-05-27");
if (approximate.Format(true) != "≈2021" || approximate.Format() != "около 2021-05-27")
    throw new Exception("Approximate date label");
rooted.HomeId = 9;
if (Tree.Read(rooted.Json()).HomeId != 9) throw new Exception("Home roundtrip");
rooted.HomeId = 100;
if (Tree.Read(rooted.Json()).HomeId != null) throw new Exception("Missing home");

var chartTree = Tree.Example();
var fan = Charts.Fan(chartTree, 5);
if (!fan.HasAncestors || fan.FilledGenerations != 1 || fan.PeopleCount != 3 || fan.Cells.Count(c => c.Id != null && c.Generation == 1) != 2)
    throw new Exception("Fan parents");
var fanRoot = Charts.Fan(chartTree, 1);
if (fanRoot.HasAncestors || fanRoot.PeopleCount != 1 || fanRoot.FilledGenerations != 0)
    throw new Exception("Fan without parents");
var three = Tree.Example();
three.People.Add(new Person(10, "Третий родитель"));
three.Links.Add(new Link(10, 5));
var fanThree = Charts.Fan(three, 5);
if (fanThree.PeopleCount != 4 || fanThree.MultiParentId != 5 || fanThree.MultiParentCount != 3 || fanThree.Cells.Count(c => c.Id != null && c.Generation == 1) != 3)
    throw new Exception("Fan with three parents");
var deepFan = new Tree();
for (int i = 1; i <= 7; i++) deepFan.People.Add(new Person(i, "Предок " + i));
for (int i = 1; i <= 6; i++) deepFan.Links.Add(new Link(i + 1, i));
var fanDeep = Charts.Fan(deepFan, 1);
if (!fanDeep.DeeperExists || fanDeep.PeopleCount != 6 || fanDeep.FilledGenerations != 5)
    throw new Exception("Fan depth limit");

var radial = Charts.Radial(chartTree, 5);
if (radial.ComponentSize != 9 || radial.Shown != 9 || radial.MaxDepth != 2 || radial.OtherPeople != 0 ||
    radial.Edges.Count(e => e.Kind == RadialEdgeKind.Extra) != 3)
    throw new Exception("Radial all");
var radialNear = Charts.Radial(chartTree, 5, 1);
if (radialNear.Shown != 7 || radialNear.Hidden != 2 || radialNear.MaxDepth != 1 || radialNear.Nodes.Any(n => n.Depth > 1))
    throw new Exception("Radial radius");
var radialPath = Charts.Select(radial, 5, 3);
if (radialPath.Path.Count != 2 || !radialPath.Path.Contains(Charts.LinkKey(3, 6)) || !radialPath.Path.Contains(Charts.LinkKey(5, 6)))
    throw new Exception("Radial path");
var radialOutside = Charts.Select(radialNear, 5, 3);
if (!radialOutside.Outside || radialOutside.Unreachable || radialOutside.Path.Count != 0)
    throw new Exception("Radial outside radius");
var disconnected = Tree.Example();
disconnected.People.Add(new Person(10, "Один"));
var radialDisconnected = Charts.Radial(disconnected, 5);
if (radialDisconnected.ComponentSize != 9 || radialDisconnected.OtherPeople != 1 || radialDisconnected.OtherComponents != 1)
    throw new Exception("Radial components");
var radialUnreachable = Charts.Select(radial, 5, 10);
if (!radialUnreachable.Unreachable || radialUnreachable.Outside)
    throw new Exception("Radial unreachable");
var counts = Charts.DescendantCounts(chartTree);
if (counts[1] != 4 || counts[5] != 3 || counts[7] != 0 || counts[6] != 3)
    throw new Exception("Descendant counts");

var sun = Charts.Sun(chartTree, 1);
if (!sun.HasDescendants || sun.Descendants != 4 || sun.Generations != 2 || sun.DirectChildren != 1 ||
    sun.LeafChildren != 0 || sun.LargestBranchId != 5 || sun.LargestBranchCount != 3 || sun.Nodes.Count != 4)
    throw new Exception("Sun tree");
if (Charts.Sun(chartTree, 7).HasDescendants) throw new Exception("Sun leaf");
var deepSun = new Tree();
for (int i = 1; i <= 7; i++) deepSun.People.Add(new Person(i, "Потомок " + i));
for (int i = 1; i <= 6; i++) deepSun.Links.Add(new Link(i, i + 1));
var sunCut = Charts.Sun(deepSun, 1);
if (sunCut.Descendants != 6 || sunCut.Generations != 5 || sunCut.Nodes.Count != 5 || sunCut.Truncated != 1)
    throw new Exception("Sun depth limit");

var timeline = Charts.Timeline(chartTree, 2026);
if (timeline.Rows.Count != 9 || timeline.Undated != 0 || timeline.WithBothDates != 4 ||
    timeline.AverageAge is not double avg || Math.Abs(avg - 78.75) > 0.001 || timeline.AverageAgeCount != 4 ||
    timeline.MinYear != 1930 || timeline.MaxYear != 2030 || timeline.NowYear != 2026 ||
    timeline.LongestAge != 83 || timeline.LongestId != 4 ||
    timeline.Rows[0].Id != 1 || timeline.Rows[^1].Id != 9)
    throw new Exception("Timeline");
if (Charts.Year("17 октября") != null || Charts.Year("июль 2005") != 2005 || Charts.Year("около осени 1963") != 1963 ||
    Charts.Year("1962–1963") != 1962 || Charts.Year("") != null)
    throw new Exception("Year parsing");
var undated = Tree.Example();
undated.People.Add(new Person(10, "Без года", "летом", ""));
var timelineUndated = Charts.Timeline(undated, 2026);
if (timelineUndated.Rows.Count != 9 || timelineUndated.Undated != 1 || timelineUndated.TotalPeople != 10)
    throw new Exception("Timeline undated");
if (Charts.Tint("#C2185B", 0.16) != "#F5DAE5") throw new Exception("Tint " + Charts.Tint("#C2185B", 0.16));
var fitSample = Charts.TryFit("Очень длинное имя", 40, 12, 600, 8);
if (fitSample is null || !fitSample.Value.Text.EndsWith('…') || fitSample.Value.Text.Length >= "Очень длинное имя".Length)
    throw new Exception("Label fit");
var savedCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
    if (Svg.N(1.5) != "1.5" || Svg.Sector(0, 0, 10, 20, 180, 270).Contains(','))
        throw new Exception("Invariant SVG numbers");
}
finally { CultureInfo.CurrentCulture = savedCulture; }
Console.WriteLine("OK: fan, radial, sun, timeline charts");

var emptyTree = new Tree();
var emptyFan = Charts.Fan(emptyTree, 0);
var emptyRadial = Charts.Radial(emptyTree, 0);
var emptySun = Charts.Sun(emptyTree, 0);
var emptyTimeline = Charts.Timeline(emptyTree, 2026);
if (emptyFan.PeopleCount != 0 || emptyRadial.Nodes.Count != 0 || emptySun.Descendants != 0 || emptyTimeline.Rows.Count != 0)
    throw new Exception("Empty tree charts");
var single = new Tree { People = [new Person(1, "Один")] };
var singleFan = Charts.Fan(single, 1);
var singleRadial = Charts.Radial(single, 1);
var singleSun = Charts.Sun(single, 1);
if (singleFan.HasAncestors || singleFan.PeopleCount != 1 || singleRadial.ComponentSize != 1 || singleRadial.MaxDepth != 0 ||
    singleRadial.Nodes.Count != 1 || singleSun.HasDescendants || Charts.Timeline(single, 2026).Rows.Count != 0)
    throw new Exception("Single person charts");
Console.WriteLine("OK: empty and single-person charts");

var radialTrail = Charts.RadialTrail(radial, 5, 3);
if (radialTrail.Count != 3 || radialTrail[0] != 5 || radialTrail[^1] != 3 || radialTrail[1] != 6)
    throw new Exception("Radial trail");
if (Charts.RadialTrail(radialNear, 5, 3).Count != 0) throw new Exception("Radial trail outside radius");
var sunCollapsed = Charts.Sun(deepSun, 1, collapsed: new HashSet<int> { 2 });
if (sunCollapsed.Nodes.Count != 1 || sunCollapsed.Descendants != 1 || sunCollapsed.Generations != 1 || sunCollapsed.Truncated != 0)
    throw new Exception("Sun collapsed branch");
var tipHyp = Charts.Tip(chartTree.People[0] with { Confidence = "Гипотеза" }, "поколение предков: 2");
if (!tipHyp.Contains("уверенность: Гипотеза") || !tipHyp.Contains("поколение предков: 2") || !tipHyp.Contains("мужчина"))
    throw new Exception("Tip text");
if (Charts.Slice(chartTree, "all", 5) is not null) throw new Exception("Slice all");
if (Charts.Slice(chartTree, "ancestors", 5) is not { Count: 2 } || Charts.Slice(chartTree, "descendants", 5) is not { Count: 3 } ||
    Charts.Slice(chartTree, "1900_1950", 5) is not { Count: 4 } || Charts.Slice(chartTree, "female", 5) is not { Count: 5 } ||
    Charts.Slice(chartTree, "male", 5) is not { Count: 4 } || Charts.Slice(chartTree, "dead", 5) is not { Count: 4 } ||
    Charts.Slice(chartTree, "nosources", 5) is not { Count: 9 } || Charts.Slice(chartTree, "documented", 5) is not { Count: 0 } ||
    Charts.Slice(chartTree, "noyear", 5) is not { Count: 0 } || Charts.Slice(chartTree, "nothypothesis", 5) is not { Count: 9 })
    throw new Exception("Slices");
var gaps = Charts.Quality(chartTree).ToDictionary(g => g.Key);
if (gaps["noyear"].People.Count != 0 || gaps["deadnoyear"].People.Count != 0 || gaps["nostatus"].People.Count != 5 ||
    gaps["notextdate"].People.Count != 9 || gaps["noplace"].People.Count != 0 || gaps["nosources"].People.Count != 9 ||
    gaps["nophoto"].People.Count != 9 || gaps["nosex"].People.Count != 0 || gaps["noroots"].People.Count != 4 ||
    gaps["hypothesis"].People.Count != 0)
    throw new Exception("Quality gaps");
var withConfidence = new Tree { Version = chartTree.Version, Name = chartTree.Name, People = [.. chartTree.People], Links = [.. chartTree.Links] };
withConfidence.People[0] = withConfidence.People[0] with { Confidence = "Документ" };
withConfidence.People.Add(new Person(10, "Без года", "летом", "") { Confidence = "Гипотеза" });
if (Tree.Read(withConfidence.Json()).People[0].Confidence != "Документ") throw new Exception("Confidence roundtrip");
if (Charts.Slice(withConfidence, "documented", 5) is not { Count: 1 } || Charts.Quality(withConfidence).First(g => g.Key == "hypothesis").People.Count != 1 ||
    Charts.Quality(withConfidence).First(g => g.Key == "noyear").People.Count != 1)
    throw new Exception("Confidence slices");
Console.WriteLine("OK: radial trail, slices, quality and confidence");

var fanCollapsed = Charts.Fan(chartTree, 5, collapsed: new HashSet<int> { 1 });
if (fanCollapsed.PeopleCount != 3 || fanCollapsed.Cells.Any(c => c.Id == 1 && c.Generation > 1) || !fanCollapsed.Cells.Any(c => c.Id == 1 && c.Generation == 1))
    throw new Exception("Fan collapsed branch");
Console.WriteLine("OK: fan collapsed branch");

var taskTree = new Tree { Version = 1, Name = "Задачи", People = [new Person(1, "Анна")], Links = [] };
taskTree.Tasks.Add(new ResearchTask(1, "Запросить метрику", "ЧЦХД") { PersonId = 1, Place = "Гришкино" });
taskTree.Tasks.Add(new ResearchTask(2, "Проверить гипотезу") { Done = true });
var taskCopy = Tree.Read(taskTree.Json());
if (taskCopy.Tasks.Count != 2 || taskCopy.Tasks[0].PersonId != 1 || taskCopy.Tasks[0].Place != "Гришкино" ||
    !taskCopy.Tasks[1].Done || taskCopy.Tasks[0].Title != "Запросить метрику")
    throw new Exception("Tasks roundtrip");
foreach (var bad in new[] {
    """{"Version":1,"Name":"T","People":[],"Links":[],"Tasks":[{"Id":1,"Title":""}]}""",
    """{"Version":1,"Name":"T","People":[],"Links":[],"Tasks":[{"Id":1,"Title":"A","PersonId":99}]}""",
    """{"Version":1,"Name":"T","People":[],"Links":[],"Tasks":[{"Id":1,"Title":"A"},{"Id":1,"Title":"B"}]}""",
    """{"Version":1,"Name":"T","People":[],"Links":[],"Tasks":null}"""
}) Reject(bad, "tasks " + bad[..Math.Min(40, bad.Length)]);
if (LifeDate.OldStyle("1914-12-23") != "10.12.1914" || LifeDate.OldStyle("1900-01-01") != "20.12.1899" ||
    LifeDate.OldStyle("1918-02-13") != "31.01.1918" || LifeDate.OldStyle("1918-02-14") != null ||
    LifeDate.OldStyle("1894") != null || LifeDate.OldStyle("17 октября") != null)
    throw new Exception("Old style dates");
if (Charts.Slice(chartTree, "nophoto", 5) is not { Count: 9 } || Charts.Slice(chartTree, "noplace", 5) is not { Count: 0 } ||
    Charts.Slice(chartTree, "noroots", 5) is not { Count: 4 } || Charts.Slice(chartTree, "hypotheses", 5) is not { Count: 0 })
    throw new Exception("Additional slices");
Console.WriteLine("OK: research tasks, old style dates, extra slices");
