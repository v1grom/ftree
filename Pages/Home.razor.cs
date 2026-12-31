using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Kindred.Pages;

public partial class Home
{
    Tree tree = new() { Version = 1 };
    Dictionary<int, (int x, int y)> pos = [];
    int selected, other;
    Person? current => tree.People.Find(p => p.Id == selected);
    string status = "Загрузка…", error = "", query = "", kind = "Родитель";
    bool ready, fit, canSave, mobile, menu, sideways, nearby;
    bool byMaiden, directory;
    void CloseMenu(){menu=false; directory=false;}
    bool Local => nearby && selected!=0 && target==0;
    bool Locked => Compact || sideways;
    string Pattern => Local ? "near" : Compact ? direction.ToString() : sideways ? "side" : "family";

    GraphKind graph = GraphKind.Tree;
    int fanCenter, radialCenter, sunRoot, radialDepth = 4, fanCompare, sunCompare;
    string chartKey = "";
    bool presentation;
    string slice = "all";
    int lastRevealedSelected = -1, lastRevealedGraph = -1;
    static readonly (GraphKind Kind, string Title, string ShortTitle, string Hint)[] Views =
    [
        (GraphKind.Tree, "Дерево", "Дерево", "Привычное дерево: карточки, связи и ручное расположение"),
        (GraphKind.Fan, "Веер предков", "Веер", "Полукруглая родословная: кольца — поколения, пунктир — неизвестный родитель"),
        (GraphKind.Radial, "Круг родства", "Круг", "Радиальная сеть: кольца — кратчайшие цепочки связей от выбранного человека"),
        (GraphKind.Sun, "Солнце потомков", "Солнце", "Круговая диаграмма ветвей: угол дуги пропорционален числу потомков"),
        (GraphKind.Timeline, "Лента жизни", "Лента", "Годы жизни по горизонтали: видно, кто с кем жил в одну эпоху")
    ];
    string GraphTitle => Views.First(v => v.Kind == graph).Title;
    string GraphHint => Views.First(v => v.Kind == graph).Hint;

    Tree? descendantCacheFor;
    Dictionary<int, int>? descendantCache;
    Dictionary<int, int> DescendantCounts()
    {
        if (!ReferenceEquals(descendantCacheFor, tree) || descendantCache is null)
        {
            descendantCacheFor = tree;
            descendantCache = Charts.DescendantCounts(tree);
        }
        return descendantCache;
    }
    int FallbackCenter()
    {
        if (tree.People.Count == 0) return 0;
        if (selected != 0 && tree.People.Any(p => p.Id == selected)) return selected;
        if (tree.HomeId is int home && tree.People.Any(p => p.Id == home)) return home;
        var degree = tree.Links.SelectMany(l => new[] { l.A, l.B }).ToLookup(i => i);
        return tree.People.MaxBy(p => degree[p.Id].Count())!.Id;
    }
    int DefaultSunRoot(Dictionary<int, int>? counts = null)
    {
        if (tree.People.Count == 0) return 0;
        var map = counts ?? DescendantCounts();
        int fallback = selected != 0 && tree.People.Any(p => p.Id == selected) ? selected
            : tree.HomeId is int home && tree.People.Any(p => p.Id == home) ? home
            : tree.People[0].Id;
        if (map.GetValueOrDefault(fallback) > 0) return fallback;
        var best = map.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).FirstOrDefault();
        return best.Key != 0 ? best.Key : fallback;
    }
    void EnsureCenters()
    {
        if (tree.People.Count == 0) return;
        if (!tree.People.Any(p => p.Id == fanCenter)) fanCenter = FallbackCenter();
        if (!tree.People.Any(p => p.Id == radialCenter)) radialCenter = FallbackCenter();
        var counts = DescendantCounts();
        bool anyDescendants = counts.Values.Any(v => v > 0);
        if (!tree.People.Any(p => p.Id == sunRoot) || (anyDescendants && counts.GetValueOrDefault(sunRoot) == 0))
            sunRoot = DefaultSunRoot(counts);
        if (sunCompare != 0 && (sunCompare == sunRoot || !tree.People.Any(p => p.Id == sunCompare) || counts.GetValueOrDefault(sunCompare) == 0))
            sunCompare = 0;
        if (fanCompare != 0 && (fanCompare == fanCenter || !tree.People.Any(p => p.Id == fanCompare)))
            fanCompare = 0;
    }
    HashSet<int>? SliceIds() => Charts.Slice(tree, slice, FallbackCenter());
    IReadOnlyList<int> CurrentRadialTrail()
    {
        if (graph != GraphKind.Radial || selected == 0) return [];
        var model = Charts.Radial(tree, RadialCenter, radialDepth == 0 ? null : radialDepth);
        return Charts.RadialTrail(model, RadialCenter, selected);
    }
    void SliceChanged(ChangeEventArgs e) => slice = Value(e);
    void SetSunCompare(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id) && (id == 0 || (tree.People.Any(p => p.Id == id) && id != SunRoot && DescendantCounts().GetValueOrDefault(id) > 0)))
            sunCompare = id;
    }
    async Task TogglePresentation()
    {
        presentation = !presentation;
        await JS.InvokeVoidAsync("view.presentation", presentation);
    }
    Task ExportChart(string format) => JS.InvokeVoidAsync("view.exportChart", tree.Name, format).AsTask();
    Task ExportSvg() => ExportChart("svg");
    Task ExportPng() => ExportChart("png");
    Task PrintChart() => JS.InvokeVoidAsync("view.printChart", false).AsTask();
    Task PrintChartMono() => JS.InvokeVoidAsync("view.printChart", true).AsTask();
    [JSInvokable]
    public void Adjacent(int direction)
    {
        if (tree.People.Count == 0) return;
        var list = tree.BySurname(byMaiden).ToList();
        int index = list.FindIndex(p => p.Id == selected);
        int next = index < 0 ? (direction > 0 ? 0 : list.Count - 1) : (index + direction + list.Count) % list.Count;
        Select(list[next].Id);
        StateHasChanged();
    }
    int FanCenter => tree.People.Any(p => p.Id == fanCenter) ? fanCenter : FallbackCenter();
    int RadialCenter => tree.People.Any(p => p.Id == radialCenter) ? radialCenter : FallbackCenter();
    int SunRoot => tree.People.Any(p => p.Id == sunRoot) ? sunRoot : DefaultSunRoot();

    void SetGraph(GraphKind next)
    {
        if (graph == next) return;
        if (next != GraphKind.Tree && tree.People.Count == 0) return;
        graph = next;
        CloseMenu();
        query = "";
        if (graph == GraphKind.Tree)
        {
            RefreshLine();
            fit = true;
            chartKey = "";
        }
        else
        {
            fit = false;
            chartKey = "";
            EnsureCenters();
        }
    }
    void SetFanCenter(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id) && tree.People.Any(p => p.Id == id))
        {
            fanCenter = id;
            if (fanCompare == id) fanCompare = 0;
        }
    }
    void SetFanCompare(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id) && (id == 0 || (tree.People.Any(p => p.Id == id) && id != FanCenter)))
            fanCompare = id;
    }
    void SetRadialCenter(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id) && tree.People.Any(p => p.Id == id)) radialCenter = id;
    }
    void SetSunRoot(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id) && tree.People.Any(p => p.Id == id))
        {
            sunRoot = id;
            if (sunCompare == id) sunCompare = 0;
        }
    }


    void PatternChanged(ChangeEventArgs args)
    {
        var value=Value(args);
        target=0; kin=([],""); folded.Clear();
        nearby=value=="near";
        sideways=value=="side";
        direction=value=="Up"?Direction.Up:value=="Down"?Direction.Down:Direction.Both;
        mode=value is "Up" or "Down" or "Both" ? LineView.Only : LineView.All;
        if ((nearby || mode==LineView.Only) && selected==0 && tree.People.Count>0){
            var degree=tree.Links.SelectMany(l=>new[]{l.A,l.B}).ToLookup(i=>i);
            Select(tree.HomeId ?? tree.People.MaxBy(p=>degree[p.Id].Count())!.Id);
            details=false;
        }
        RefreshLine(); fit=true;
    }

    List<Tree> past = [], future = [];
    DotNetObjectReference<Home>? self;
    static string Value(ChangeEventArgs e) => e.Value?.ToString()?.Trim() ?? "";
    string OptionLabel(Person p) => p.ListName(byMaiden) + (Charts.Year(p.Birth) is int year ? $" · {year}" : "");
    static string Initials(Person p) => string.Concat(p.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s => s[..1])).ToUpperInvariant();
    static MarkupString Icon(string name) => new($"<i style='mask-image:url(icons/{name}.svg)'></i>");

    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first)
        {
            try
            {
                var json = await JS.InvokeAsync<string?>("view.load");
                tree = json == null ? new Tree { Version = 1 } : Tree.Read(json);
                canSave = true;
                status = json == null ? "Данных пока нет" : "Сохранено локально";
            }
            catch
            {
                error = "Не удалось прочитать хранилище. Автосохранение отключено. Используйте экспорт.";
                status = "Без сохранения";
            }
            pos = tree.Arrange();

            mobile=!await JS.InvokeAsync<bool>("view.wide");
            ready = fit = true;
            StateHasChanged();
        }
        else if (fit && graph == GraphKind.Tree)
        {
            fit = false;
            self ??= DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("view.init", self, selected == 0 ? tree.HomeId : selected);
        }
        else if (graph != GraphKind.Tree)
        {
            var key = graph switch
            {
                GraphKind.Fan => $"fan:{FanCenter}:{fanCompare}",
                GraphKind.Radial => $"radial:{RadialCenter}:{radialDepth}",
                GraphKind.Sun => $"sun:{SunRoot}:{sunCompare}",
                _ => "timeline"
            };
            bool chartChanged = key != chartKey;
            if (chartChanged)
            {
                chartKey = key;
                await JS.InvokeVoidAsync("view.centerCharts");
            }
            if (chartChanged || selected != lastRevealedSelected || (int)graph != lastRevealedGraph)
            {
                lastRevealedSelected = selected;
                lastRevealedGraph = (int)graph;
                if (selected != 0) await JS.InvokeVoidAsync("view.revealSelected");
            }
        }
    }
    [JSInvokable]
    public void ScreenChanged(bool small)
    {
        mobile=small; menu=false; details=!small; fit=graph==GraphKind.Tree; StateHasChanged();
    }
    public void Dispose() => self?.Dispose();
    Person? draft;
    string panel="Основное", relation="";
    bool audit, explore, tasksOpen;
    string taskTitle="", taskPlace="", taskNote="";
    int taskPerson;
    int OpenTasks => tree.Tasks.Count(x => !x.Done);
    void TaskPersonChanged(ChangeEventArgs e)
    {
        if (int.TryParse(Value(e), out var id)) taskPerson = id;
    }
    async Task AddTask()
    {
        var title = taskTitle.Trim();
        if (title == "") { error = "Укажите, что нужно найти."; return; }
        int id = tree.Tasks.Select(x => x.Id).DefaultIfEmpty().Max() + 1;
        var note = taskNote.Trim();
        var place = taskPlace.Trim();
        var personId = taskPerson;
        await Change(t => t.Tasks.Add(new ResearchTask(id, title, note) { PersonId = personId, Place = place }));
        if (error == "") { taskTitle = taskPlace = taskNote = ""; taskPerson = 0; }
    }
    Task ToggleTask(ResearchTask task, ChangeEventArgs e)
    {
        bool done = e.Value is bool value && value;
        return Change(t =>
        {
            int i = t.Tasks.FindIndex(x => x.Id == task.Id);
            if (i >= 0) t.Tasks[i] = t.Tasks[i] with { Done = done };
        });
    }
    Task DeleteTask(int id) => Change(t => t.Tasks.RemoveAll(x => x.Id == id));
    async Task OpenEntry(Person p){
        explore=false;
        await Find(p);
    }
    enum LineView { All, Highlight, Only }
    enum Direction { Both, Up, Down }
    LineView mode = LineView.Highlight;
    Direction direction;
    bool details = true;
    bool ShowingLine => selected != 0 && target == 0 && mode != LineView.All;
    bool Compact => Local || ShowingLine && mode == LineView.Only;
    HashSet<int> line = [];
    int ancestors, descendants;
    Dictionary<int, (int x, int y)>? compactPositions;

    void RefreshLine()
    {
        compactPositions = null;
        line.Clear();
        if (sideways)
        {
            compactPositions=tree.ArrangeLine(tree.People.Select(p=>p.Id).ToHashSet())
                .ToDictionary(k=>k.Key,k=>(k.Value.y/168*300,(int)Math.Round(k.Value.x*0.68)));
            return;
        }
        if (selected == 0) return;
        var (up, down) = tree.DirectLine(selected);
        ancestors = up.Count;
        descendants = down.Count;
        line.Add(selected);
        if (direction != Direction.Down) line.UnionWith(up);
        if (direction != Direction.Up) line.UnionWith(down);
        if(Local){
            line.Clear(); line.Add(selected);
            foreach(var l in tree.Links.Where(l=>l.A==selected || l.B==selected)){
                line.Add(l.A); line.Add(l.B);
            }
            var parents=tree.Links.Where(l=>!l.Couple && l.B==selected).Select(l=>l.A).ToHashSet();
            line.UnionWith(tree.Links.Where(l=>!l.Couple && parents.Contains(l.A)).Select(l=>l.B));
        }
        if (Compact) compactPositions = tree.ArrangeLine(line);
    }

    void SetView(LineView view, Direction scope)
    {

        nearby=sideways=false;
        mode = view;
        direction = scope;
        RefreshLine();
        fit = true;
    }

    void CloseDetails()
    {
        if (target != 0) Select(0);
        else ToggleDetails();
    }

    void ToggleDetails()
    {
        details = !details;
        fit = true;
    }

    int target;
    HashSet<int> folded=[];
    (List<int> path,string label) kin=([],"");
    void Compare(ChangeEventArgs e){
        target=int.Parse(Value(e));
        folded.Clear();
        kin=target==0 ? ([],"") : tree.Kin(selected,target);
        RefreshLine();
        fit=true;
    }
    void ToggleBranch(){
        if(!folded.Add(selected)) folded.Remove(selected);
        target=0; kin=([],""); RefreshLine(); fit=true;
    }
    void Select(int id)
    {
        bool first = selected == 0;
        bool treeMode = graph == GraphKind.Tree;
        if (treeMode) fit |= Compact || (id != 0 && first);
        CloseMenu();
        if(id==0){
            if (treeMode)
            {
                nearby=false;
                if(mode==LineView.Only) mode=LineView.All;
            }
        }
        if (id == 0 || first) details = !mobile;
        if (mobile && id!=0) { details=false; if (treeMode) fit=true; }
        if (id == 0 && treeMode) direction = Direction.Both;
        audit = false;
        if (id != 0) tasksOpen = false;
        draft = null;
        panel = "Основное";
        target = other = 0;
        kin = ([], "");
        selected = id;
        query = "";
        if (treeMode)
        {
            RefreshLine();
            fit |= Compact;
        }
    }
    async Task SearchKey(KeyboardEventArgs e)
    {
        if (e.Key == "Escape") { CloseMenu(); query = ""; }
        if (e.Key == "Enter" && query.Trim() != "" &&
            tree.BySurname(byMaiden).FirstOrDefault(p => p.Matches(query)) is {} match)
            await Find(match);
    }
    void GoHome()
    {
        folded.Clear();
        sideways = false;
        Select(0);
        fit = true;
    }
    async Task Find(Person p)
    {
        folded.Clear(); Select(p.Id);
        if (graph != GraphKind.Tree) return;
        if (Locked || mobile || fit) { fit=true; return; }
        fit = false;
        await JS.InvokeVoidAsync("view.center", pos[p.Id].x, pos[p.Id].y);
    }
    async Task Save()
    {
        if (!canSave) return;
        status = "Сохранение…";
        try { await JS.InvokeVoidAsync("view.save", tree.Json()); status = "Сохранено локально"; }
        catch { status = "Ошибка сохранения"; error = "Не удалось сохранить дерево. Экспортируйте его сейчас."; }
    }
    async Task Change(Action<Tree> action, bool arrange = false)
    {

        try
        {
            // Copy positions for dragging, share immutable photo strings across undo snapshots.
            var next = new Tree {Version=tree.Version,Name=tree.Name,HomeId=tree.HomeId,
                People=tree.People.Select(p=>p with {}).ToList(),Links=[..tree.Links],
                Tasks=tree.Tasks.Select(x=>x with {}).ToList()};
            action(next);
            if (next.HomeId==tree.HomeId && next.Name==tree.Name && tree.People.SequenceEqual(next.People) &&
                tree.Links.SequenceEqual(next.Links) && tree.Tasks.SequenceEqual(next.Tasks)) return;
            if(next.People.Any(p=>string.IsNullOrWhiteSpace(p.Name)))
                throw new InvalidDataException("Укажите имя или фамилию.");
            pos = next.Arrange();
            past.Add(tree);
            if (past.Count > 60) past.RemoveAt(0);
            future.Clear();
            tree = next; error = "";
            if (graph == GraphKind.Tree) fit |= arrange;
            if (tree.People.Count == 0) graph = GraphKind.Tree;
            else if (graph != GraphKind.Tree) EnsureCenters();
            if (current == null) Select(0);
            else
            {
                if (target != 0) kin = tree.Kin(selected, target);
                RefreshLine();
            }
            await Save();
        }
        catch (InvalidDataException ex) { error = ex.Message; }
    }
    async Task History(List<Tree> source, List<Tree> target)
    {
        if (source.Count == 0) return;
        folded.Clear(); target.Add(tree);
        tree = source[^1]; source.RemoveAt(source.Count - 1);
        pos = tree.Arrange(); error = ""; Select(current?.Id ?? 0);
        if (tree.People.Count == 0) graph = GraphKind.Tree;
        fit = graph == GraphKind.Tree;
        if (graph != GraphKind.Tree) EnsureCenters();
        await Save();
    }
    Task Edit(Func<Person, Person> edit) => Change(t =>
    {
        int i = t.People.FindIndex(p => p.Id == selected);
        t.People[i] = edit(t.People[i]);
    });
    async Task Rename()
    {
        var s = await JS.InvokeAsync<string?>("prompt", "Название древа", tree.Name);
        if (!string.IsNullOrWhiteSpace(s)) await Change(t => t.Name = s.Trim());
    }
    Task UpdatePerson(Person next) => next.Id==selected ? Edit(_=>next) : Task.CompletedTask;
    void Begin(string role=""){
        menu=false; audit=false; tasksOpen=false; relation=role; query="";
        draft=new Person(0,""){Sex=role=="Отец"?"М":role=="Мать"?"Ж":""};
    }
    Task Add(bool link){
        if(!link && graph!=GraphKind.Tree) SetGraph(GraphKind.Tree);
        if(link && other!=0) return Insert(null,other,kind);
        Begin(link?kind:"");
        return Task.CompletedTask;
    }
    Task Create() => Insert(draft,tree.People.Select(p=>p.Id).DefaultIfEmpty().Max()+1,relation);
    async Task Insert(Person? entry,int id,string role){
        await Change(t=>{
            if(entry!=null) t.People.Add(entry with {Id=id});
            if(role!="") t.Links.Add(role is "Родитель" or "Отец" or "Мать"
                ? new(id,selected) : new(selected,id,role=="Партнёр"));
        },true);
        if(error==""){folded.Clear(); Select(id);}
    }
    async Task Delete()
    {
        if (await JS.InvokeAsync<bool>("confirm", $"Удалить карточку «{current?.Name}» и её связи?"))
            await Change(t => {
                t.Links.RemoveAll(l => l.A == selected || l.B == selected);
                t.People.RemoveAll(p => p.Id == selected);
                t.Tasks = t.Tasks.Select(x => x.PersonId == selected ? x with { PersonId = 0 } : x).ToList();
                if(t.HomeId==selected) t.HomeId=null;
            }, true);
    }
    Task Auto() => Change(t => { foreach (var p in t.People) p.X = p.Y = null; }, true);
    [JSInvokable]
    public async Task Move(int id, int x, int y)
    {
        if (Locked) return;
        await Change(t => { var p = t.People.First(p => p.Id == id); p.X = x; p.Y = y; });
        StateHasChanged();
    }
    Task Theme() => JS.InvokeVoidAsync("view.theme").AsTask();
    Task Zoom(double factor) => JS.InvokeVoidAsync("view.zoom", factor).AsTask();
    Task ResetZoom() => JS.InvokeVoidAsync("view.reset").AsTask();
    Task FitView() => JS.InvokeVoidAsync("view.fit").AsTask();
    Task Poster() => JS.InvokeVoidAsync("poster",tree.Name).AsTask();
    Task ExportGedcom() => JS.InvokeVoidAsync("view.download", tree.Name, Gedcom.Write(tree), "ged").AsTask();
    Task Export() => JS.InvokeVoidAsync("view.download", tree.Name, tree.Json()).AsTask();
    async Task NewTree()
    {
        var name = await JS.InvokeAsync<string?>("prompt", "Текущее дерево будет заменено. Сначала экспортируйте его. Название нового древа", "Моё древо");
        if (!string.IsNullOrWhiteSpace(name)) await Replace(new() { Version = 1, Name = name.Trim() });
    }
    Task LoadExample() => tree.People.Count == 0 ? Replace(Tree.Example()) : Task.CompletedTask;
    async Task Replace(Tree next)
    {
        folded.Clear(); Select(0);
        await Change(t => { t.HomeId = next.HomeId; t.Name = next.Name; t.People = next.People; t.Links = next.Links; t.Tasks = next.Tasks; }, true);
    }
    async Task Import(InputFileChangeEventArgs e)
    {
        try
        {
            using var reader = new StreamReader(e.File.OpenReadStream(128 * 1024 * 1024));
            var content=await reader.ReadToEndAsync();
            var next = content.TrimStart().StartsWith("0 HEAD", StringComparison.Ordinal)
                ? Gedcom.Read(content, Path.GetFileNameWithoutExtension(e.File.Name)) : Tree.Read(content);
            if (await JS.InvokeAsync<bool>("confirm", $"Заменить текущее древо на «{next.Name}»? Людей в файле — {next.People.Count}.")) await Replace(next);
        }
        catch { error = "Файл не принят. Проверьте формат Kindred JSON или GEDCOM UTF-8, связи и размер до 128 МБ."; }
    }
}
