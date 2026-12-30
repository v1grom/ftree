using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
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
            Select(tree.People.MaxBy(p=>degree[p.Id].Count())!.Id);
            details=false;
        }
        RefreshLine(); fit=true;
    }

    List<Tree> past = [], future = [];
    DotNetObjectReference<Home>? self;
    static string Value(ChangeEventArgs e) => e.Value?.ToString()?.Trim() ?? "";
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
        else if (fit)
        {
            fit = false;
            self ??= DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("view.init", self, selected);
        }
    }
    [JSInvokable]
    public void ScreenChanged(bool small)
    {
        mobile=small; menu=false; details=!small; fit=true; StateHasChanged();
    }
    public void Dispose() => self?.Dispose();
    Person? draft;
    string panel="Основное", relation="";
    bool audit, explore;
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
        fit |= Compact || (id != 0 && first);
        CloseMenu();
        if(id==0){
            nearby=false;
            if(mode==LineView.Only) mode=LineView.All;
        }
        if (id == 0 || first) details = !mobile;
        if (mobile && id!=0) { details=false; fit=true; }
        if (id == 0) direction = Direction.Both;
        audit = false;
        draft = null;
        panel = "Основное";
        target = other = 0;
        kin = ([], "");
        selected = id;
        query = "";
        RefreshLine();
        fit |= Compact;
    }
    async Task Find(Person p)
    {
        folded.Clear(); Select(p.Id);
        if (Locked || mobile) { fit=true; return; }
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
            var next = new Tree {Version=tree.Version,Name=tree.Name,
                People=tree.People.Select(p=>p with {}).ToList(),Links=[..tree.Links]};
            action(next);
            if (next.Name==tree.Name && tree.People.SequenceEqual(next.People) && tree.Links.SequenceEqual(next.Links)) return;
            if(next.People.Any(p=>string.IsNullOrWhiteSpace(p.Name)))
                throw new InvalidDataException("Укажите имя или фамилию.");
            pos = next.Arrange();
            past.Add(tree);
            if (past.Count > 60) past.RemoveAt(0);
            future.Clear();
            tree = next; error = ""; fit |= arrange;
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
        pos = tree.Arrange(); fit = true; error = ""; Select(current?.Id ?? 0);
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
        menu=false; audit=false; relation=role; query="";
        draft=new Person(0,""){Sex=role=="Отец"?"М":role=="Мать"?"Ж":""};
    }
    Task Add(bool link){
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
            await Change(t => { t.Links.RemoveAll(l => l.A == selected || l.B == selected); t.People.RemoveAll(p => p.Id == selected); }, true);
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
        await Change(t => { t.Name = next.Name; t.People = next.People; t.Links = next.Links; }, true);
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
