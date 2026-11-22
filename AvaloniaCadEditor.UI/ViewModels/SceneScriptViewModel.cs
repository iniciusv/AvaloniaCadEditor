using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Library;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Application.Services;
using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.Scripting;
using AvaloniaCadEditor.UI.Services;
using Microsoft.CodeAnalysis.Text;

namespace AvaloniaCadEditor.UI.ViewModels;

/// <summary>
/// Editor de código da cena. A cena tem sempre vários arquivos (Cena.cs, Pecas/...), e mora em um de dois lugares:
/// <list type="bullet">
/// <item>cena virtual (<see cref="SceneProject.InMemory"/>), a do app quando nenhuma pasta foi aberta: os
/// arquivos só existem na memória; "Salvar cena em pasta…" a grava;</item>
/// <item>pasta com .csproj: o disco é a fonte da verdade, e mudanças feitas fora do app (ex.: por uma IA
/// externa) recarregam e reexecutam a cena.</item>
/// </list>
/// </summary>
public class SceneScriptViewModel : INotifyPropertyChanged, IPartCodeEditor, ICodeEditorCommands
{
    private const int ReloadDebounceMs = 300;

    private readonly ISceneEvaluator? _sceneEvaluator;
    private readonly IFilePickerService? _filePickerService;
    private readonly CadViewModel _cadViewModel;
    private readonly CodeHistoryManager _history = new();
    private readonly Action<Action> _uiInvoker;
    private readonly ISceneCodeNavigator _codeNavigator;
    private readonly IPartSolidTracer _partSolidTracer;
    private readonly IPartConverter _partConverter;
    private readonly IPartMerger _partMerger;
    private readonly ILastSceneProvider _lastSceneProvider;

    // A cena aberta: uma pasta, ou a cena virtual (SceneProject.InMemory) quando nenhuma pasta foi aberta.
    // Texto de cada arquivo em memória e, com pasta, o último conteúdo visto em disco.
    private SceneProject _project = SceneProject.InMemory();
    private readonly Dictionary<string, string> _documents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _diskTexts = new(StringComparer.OrdinalIgnoreCase);
    // Cena virtual: os textos com que ela nasceu, para saber se há o que perder ao descartá-la.
    private readonly Dictionary<string, string> _inMemoryBaseline = new(StringComparer.OrdinalIgnoreCase);
    private readonly IConfirmationService? _confirmationService;
    private string? _activeFile;
    private string _entryFile = SceneProject.DefaultEntryFile;
    private FileSystemWatcher? _watcher;
    private Timer? _reloadTimer;

    public SceneScriptViewModel(
        CadViewModel cadViewModel,
        ISceneEvaluator? sceneEvaluator,
        IFilePickerService? filePickerService,
        Action<Action>? uiInvoker = null,
        ISceneCodeNavigator? codeNavigator = null,
        ILastSceneProvider? lastSceneProvider = null,
        IPartSolidTracer? partSolidTracer = null,
        IPartConverter? partConverter = null,
        IPartMerger? partMerger = null,
        IConfirmationService? confirmationService = null)
    {
        _confirmationService = confirmationService;
        _codeNavigator = codeNavigator ?? new AvaloniaCadEditor.Infrastructure.Scripting.RoslynCodeNavigator();
        _partSolidTracer = partSolidTracer ?? new AvaloniaCadEditor.Infrastructure.Scripting.RoslynPartSolidTracer();
        _partConverter = partConverter ?? new AvaloniaCadEditor.Infrastructure.Scripting.RoslynPartConverter();
        _partMerger = partMerger ?? new AvaloniaCadEditor.Infrastructure.Scripting.RoslynPartMerger();
        _cadViewModel = cadViewModel;
        _sceneEvaluator = sceneEvaluator;
        _filePickerService = filePickerService;
        _uiInvoker = uiInvoker ?? (action => Avalonia.Threading.Dispatcher.UIThread.Post(action));
        _lastSceneProvider = lastSceneProvider ?? new AvaloniaCadEditor.Infrastructure.Settings.JsonLastSceneProvider();

        GenerateCodeCommand = new RelayCommand(() =>
        {
            // O gerador foi castrado. O código agora é a fonte da verdade.
        });
        RunCodeCommand = new RelayCommand(async () => await RunCodeAsync());

        LoadCodeFromFileCommand = new RelayCommand(async () =>
        {
            if (_filePickerService == null) return;
            var path = await _filePickerService.OpenFileAsync("Carregar Código C#", new[] { "*.cs" });
            if (!string.IsNullOrEmpty(path))
            {
                if (!await ConfirmDiscardInMemoryAsync()) return;
                // O arquivo vira o Cena.cs de uma cena virtual nova: carregar não é abrir a pasta dele.
                OpenInMemoryScene(File.ReadAllText(path));
                await RunCodeAsync();
                _cadViewModel.StatusText = $"✓ Modelo carregado de: {Path.GetFileName(path)}";
            }
        });

        SaveCodeToFileCommand = new RelayCommand(async () =>
        {
            if (_filePickerService == null) return;
            var path = await _filePickerService.SaveFileAsync("Salvar Modelo como C#", ".cs", "Model.cs");
            if (!string.IsNullOrEmpty(path))
            {
                File.WriteAllText(path, GeneratedCSharpCode);
                _cadViewModel.StatusText = $"✓ Modelo salvo em: {Path.GetFileName(path)}";
            }
        });

        SaveSceneToFolderCommand = new RelayCommand(async () => await ReportingFailureAsync(SaveSceneToFolderAsync));
        NewSceneCommand = new RelayCommand(async () => await ReportingFailureAsync(NewSceneAsync));
        OpenSceneCommand = new RelayCommand(async () => await ReportingFailureAsync(OpenSceneAsync));
        LoadLastSceneCommand = new RelayCommand(async () => await ReportingFailureAsync(LoadLastSceneAsync));
        CreateFileCommand = new RelayCommand(async () => await CreateFileAsync());
        GoToFirstErrorCommand = new RelayCommand(GoToFirstError);
        InsertPartCommand = new RelayCommand(async () => await InsertPartAsync(SelectedPartType));
        ConfirmRenameCommand = new RelayCommand(async () => await ConfirmRenameAsync());
        CancelRenameCommand = new RelayCommand(CancelRename);
        CloseReferencesCommand = new RelayCommand(CloseReferences);

        OpenInMemoryScene(string.Empty);
    }

    public ICommand SaveSceneToFolderCommand { get; }
    public ICommand GenerateCodeCommand { get; }
    public ICommand RunCodeCommand { get; }
    public ICommand LoadCodeFromFileCommand { get; }
    public ICommand SaveCodeToFileCommand { get; }
    public ICommand NewSceneCommand { get; }
    public ICommand OpenSceneCommand { get; }
    public ICommand LoadLastSceneCommand { get; }
    public ICommand CreateFileCommand { get; }
    public ICommand GoToFirstErrorCommand { get; }
    public ICommand InsertPartCommand { get; }
    public ICommand ConfirmRenameCommand { get; }
    public ICommand CancelRenameCommand { get; }
    public ICommand CloseReferencesCommand { get; }

    // ---------------------------------------------------------------- Erros da última execução

    private IReadOnlyList<ScriptDiagnostic> _errors = Array.Empty<ScriptDiagnostic>();

    /// <summary>Erros da última execução. Enquanto houver, a cena mostrada é a última válida.</summary>
    public IReadOnlyList<ScriptDiagnostic> Errors => _errors;

    public bool HasErrors => _errors.Count > 0;

    /// <summary>Primeiro erro formatado (arquivo, linha e mensagem) + quantos outros há.</summary>
    public string? ErrorSummary
    {
        get
        {
            if (_errors.Count == 0) return null;
            var first = _errors[0];
            string where = string.IsNullOrEmpty(first.FilePath) ? string.Empty : $"{first.FilePath}({first.Line}): ";
            string more = _errors.Count > 1 ? $"  (+{_errors.Count - 1} erro(s))" : string.Empty;
            return $"{where}{first.Message}{more}";
        }
    }

    /// <summary>Linhas (1-based) com erro no arquivo mostrado no editor.</summary>
    public IReadOnlyList<int> ActiveFileErrorLines
    {
        get
        {
            string current = _activeFile ?? string.Empty;
            return _errors
                .Where(e => e.Line > 0 && string.Equals(NormalizeErrorPath(e.FilePath), current, StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Line)
                .Distinct()
                .ToList();
        }
    }

    private string NormalizeErrorPath(string path) =>
        !string.IsNullOrEmpty(path) ? _project.ToRelativePath(path) : path;

    private void SetErrors(IReadOnlyList<ScriptDiagnostic> errors)
    {
        _errors = errors;
        OnPropertyChanged(nameof(Errors));
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(ErrorSummary));
        OnPropertyChanged(nameof(ActiveFileErrorLines));
    }

    /// <summary>Abre no editor o arquivo do primeiro erro.</summary>
    public void GoToFirstError()
    {
        var first = _errors.FirstOrDefault(e => !string.IsNullOrEmpty(e.FilePath));
        if (first == null) return;
        string file = NormalizeErrorPath(first.FilePath);
        if (_documents.ContainsKey(file) && !string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(file);
        }
    }

    // ---------------------------------------------------------------- Novo arquivo

    private string _newFileName = string.Empty;

    /// <summary>Nome digitado para o próximo arquivo (ex.: "Suporte" cria Pecas/Suporte.cs).</summary>
    public string NewFileName
    {
        get => _newFileName;
        set { _newFileName = value ?? string.Empty; OnPropertyChanged(); }
    }

    /// <summary>Cria um arquivo de peça na cena, abre no editor e reexecuta.</summary>
    public async Task CreateFileAsync()
    {
        string relative;
        string text;
        try
        {
            if (_project.IsInMemory)
            {
                // Cena virtual: o arquivo só existe aqui.
                var file = SceneProjectTemplate.PartFile(_project, NewFileName);
                if (_documents.ContainsKey(file.FilePath))
                    throw new InvalidOperationException($"O arquivo '{file.FilePath}' já existe.");
                (relative, text) = (file.FilePath, file.Text);
            }
            else
            {
                relative = SceneProjectTemplate.CreatePartFile(_project, NewFileName);
                text = File.ReadAllText(_project.ToFullPath(relative));
                _diskTexts[relative] = text;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            _cadViewModel.StatusText = $"✗ {ex.Message}";
            return;
        }

        SyncActiveDocument();
        _documents[relative] = text;
        RefreshFileList();
        SwitchActiveFile(relative);
        NewFileName = string.Empty;
        _cadViewModel.StatusText = $"✓ Criado {relative}";
        await RunCodeAsync();
    }

    private string _generatedCSharpCode = string.Empty;
    public string GeneratedCSharpCode
    {
        get => _generatedCSharpCode;
        set
        {
            _generatedCSharpCode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowLoadLastSceneButton));
        }
    }

    // ---------------------------------------------------------------- Modo projeto

    /// <summary>Arquivos da cena aberta (relativos à pasta), para o seletor do editor.</summary>
    public ObservableCollection<string> ProjectFiles { get; } = new();

    /// <summary>A cena aberta: uma pasta ou a cena virtual (<see cref="SceneProject.IsInMemory"/>). Nunca nula.</summary>
    public SceneProject Project => _project;

    /// <summary>A cena tem pasta (false na cena virtual, que só existe na memória).</summary>
    public bool IsSceneOnDisk => !_project.IsInMemory;

    public string ProjectName => _project.Name;

    /// <summary>Arquivo de entrada da cena (o único com statements top-level).</summary>
    public string EntryFile => _entryFile;

    /// <summary>Fontes atuais de todos os arquivos da cena (com o texto ainda não salvo do editor), para dar contexto à IA.</summary>
    public IReadOnlyList<ScriptDocument> GetSceneDocuments() => CurrentDocuments();

    /// <summary>Arquivo mostrado no editor. Trocar de arquivo guarda o texto atual em memória.</summary>
    public string? ActiveFile
    {
        get => _activeFile;
        set
        {
            if (value == null || string.Equals(value, _activeFile, StringComparison.OrdinalIgnoreCase)) return;
            if (!_documents.ContainsKey(value)) return;
            SwitchActiveFile(value);
        }
    }

    public async Task NewSceneAsync()
    {
        if (_filePickerService == null) return;
        if (!await ConfirmDiscardInMemoryAsync()) return;
        var folder = await _filePickerService.OpenFolderAsync("Escolha uma pasta vazia para a nova cena");
        if (string.IsNullOrEmpty(folder)) return;

        try
        {
            SceneProjectTemplate.Create(folder, SceneToolPaths.FromCurrentProcess());
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            _cadViewModel.StatusText = $"✗ {ex.Message}";
            return;
        }

        await OpenProjectCoreAsync(folder);
    }

    public async Task OpenSceneAsync()
    {
        if (_filePickerService == null) return;
        if (!await ConfirmDiscardInMemoryAsync()) return;
        var folder = await _filePickerService.OpenFolderAsync("Abrir pasta da cena");
        if (string.IsNullOrEmpty(folder)) return;
        await OpenProjectCoreAsync(folder);
    }

    /// <summary>
    /// Abre a cena da pasta, passa a observá-la e executa. Sai da cena virtual atual: se ela tem mudanças,
    /// pergunta antes (<see cref="ConfirmDiscardInMemoryAsync"/>).
    /// </summary>
    public async Task OpenProjectAsync(string folder)
    {
        if (!await ConfirmDiscardInMemoryAsync()) return;
        await OpenProjectCoreAsync(folder);
    }

    private async Task OpenProjectCoreAsync(string folder)
    {
        SceneProject project;
        IReadOnlyList<ScriptDocument> documents;
        try
        {
            project = SceneProject.Load(folder);
            documents = project.ReadDocuments();
            SceneProjectTemplate.RefreshGeneratedFiles(project);
        }
        catch (Exception ex)
        {
            // Qualquer falha ao ler a pasta vira mensagem: o comando é async void e a exceção
            // morreria sem a janela mostrar nada.
            _cadViewModel.StatusText = $"✗ {ex.Message}";
            return;
        }

        ReplaceScene(project, documents);
        StartWatcher();

        _lastSceneProvider.SetLastScenePath(folder);
        OnPropertyChanged(nameof(ShowLoadLastSceneButton));

        await RunCodeAsync();
    }

    /// <summary>
    /// Troca a cena aberta (pasta ou virtual) pelos documentos dados, sem executar: para o watcher, limpa
    /// o estado da anterior e abre o arquivo de entrada.
    /// </summary>
    private void ReplaceScene(SceneProject project, IReadOnlyList<ScriptDocument> documents)
    {
        _watcher?.Dispose();
        _watcher = null;
        _reloadTimer?.Dispose();
        _reloadTimer = null;

        _project = project;
        _documents.Clear();
        _diskTexts.Clear();
        _inMemoryBaseline.Clear();
        _crossFileUndo.Clear();
        _crossFileRedo.Clear();
        _activeFile = null;
        foreach (var doc in documents)
        {
            _documents[doc.FilePath] = doc.Text;
            if (project.IsInMemory) _inMemoryBaseline[doc.FilePath] = doc.Text;
            else _diskTexts[doc.FilePath] = doc.Text;
        }

        _entryFile = SceneProject.FindEntryFile(documents);
        if (!_documents.ContainsKey(_entryFile))
        {
            _documents[_entryFile] = string.Empty;
            if (project.IsInMemory) _inMemoryBaseline[_entryFile] = string.Empty;
        }

        RefreshFileList();
        SwitchActiveFile(_entryFile);

        OnPropertyChanged(nameof(Project));
        OnPropertyChanged(nameof(IsSceneOnDisk));
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(HasInMemoryChanges));
    }

    // ---------------------------------------------------------------- Cena virtual

    /// <summary>
    /// Abre uma cena virtual nova, só na memória, com <c>Cena.cs</c> = <paramref name="entryText"/>. É a cena
    /// do app quando nenhuma pasta foi aberta: tem arquivos, <c>Pecas/</c> e biblioteca como uma pasta, mas
    /// nada vai para o disco. Não executa.
    /// </summary>
    public void OpenInMemoryScene(string entryText)
    {
        ReplaceScene(SceneProject.InMemory(), new[] { new ScriptDocument(SceneProject.DefaultEntryFile, entryText) });
        OnPropertyChanged(nameof(ShowLoadLastSceneButton));
    }

    /// <summary>A cena é virtual e algum arquivo difere de como ela nasceu (ou foi criado depois).</summary>
    public bool HasInMemoryChanges
    {
        get
        {
            if (!_project.IsInMemory) return false;
            SyncActiveDocument();
            return _documents.Count != _inMemoryBaseline.Count
                || _documents.Any(kv => !_inMemoryBaseline.TryGetValue(kv.Key, out var start) || start != kv.Value);
        }
    }

    /// <summary>
    /// Antes de sair da cena virtual: true se pode seguir (sem mudanças, sem quem pergunte, ou o usuário
    /// aceitou descartar).
    /// </summary>
    public async Task<bool> ConfirmDiscardInMemoryAsync()
    {
        if (_confirmationService == null || !HasInMemoryChanges) return true;
        return await _confirmationService.ConfirmAsync(
            "Descartar a cena temporária?",
            "A cena temporária só existe na memória e tem mudanças que não foram salvas. " +
            "Para guardá-la, cancele e use \"Salvar cena em pasta…\".",
            "Descartar",
            "Cancelar");
    }

    /// <summary>
    /// "Salvar cena em pasta…": grava os arquivos da cena virtual numa pasta vazia (com .csproj, AGENTS.md…,
    /// como a Nova cena) e passa a trabalhar nela.
    /// </summary>
    public async Task SaveSceneToFolderAsync()
    {
        if (_filePickerService == null) return;
        if (!_project.IsInMemory)
        {
            _cadViewModel.StatusText = $"A cena já está em disco: {_project.RootPath}";
            return;
        }
        var folder = await _filePickerService.OpenFolderAsync("Escolha uma pasta vazia para salvar a cena");
        if (string.IsNullOrEmpty(folder)) return;
        await SaveSceneToFolderAsync(folder);
    }

    /// <summary>Grava a cena virtual em <paramref name="folder"/> (vazia ou inexistente) e a abre de lá.</summary>
    public async Task SaveSceneToFolderAsync(string folder)
    {
        var documents = CurrentDocuments();
        try
        {
            SceneProjectTemplate.CreateFrom(folder, SceneToolPaths.FromCurrentProcess(), documents);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            _cadViewModel.StatusText = $"✗ {ex.Message}";
            return;
        }
        await OpenProjectCoreAsync(folder);
    }

    /// <summary>
    /// Roda a ação de um comando mostrando a falha no status. Os comandos são <c>async void</c>:
    /// sem isto, uma exceção no meio do caminho só fazia o botão parecer não ter feito nada.
    /// </summary>
    private async Task ReportingFailureAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _cadViewModel.StatusText = $"✗ {ex.Message}";
            Console.WriteLine($"[Cena] {ex}");
        }
    }

    /// <summary>Carrega a cena da última inicialização, se houver uma registrada e ela ainda existir.</summary>
    public async Task LoadLastSceneAsync()
    {
        string? folder = _lastSceneProvider.GetLastScenePath();
        if (string.IsNullOrEmpty(folder))
        {
            _cadViewModel.StatusText = "Nenhuma última cena registrada.";
            return;
        }
        if (!Directory.Exists(folder))
        {
            _cadViewModel.StatusText = $"✗ A última cena não existe mais: {folder}";
            return;
        }

        if (!await ConfirmDiscardInMemoryAsync()) return;
        _cadViewModel.StatusText = $"Abrindo {folder}…";
        await OpenProjectCoreAsync(folder);
    }

    /// <summary>Só mostra o botão "Última" na cena virtual ainda intocada (estado inicial).</summary>
    public bool ShowLoadLastSceneButton =>
        _project.IsInMemory && !HasInMemoryChanges && HasLastScene;

    public bool HasLastScene => !string.IsNullOrEmpty(_lastSceneProvider.GetLastScenePath());

    /// <summary>Fecha a pasta e volta a uma cena virtual vazia (não executa nem pergunta).</summary>
    public void CloseProject()
    {
        if (_project.IsInMemory) return;
        OpenInMemoryScene(string.Empty);
    }

    /// <summary>
    /// Relê a pasta e aplica o que mudou fora do app. O disco vence: um arquivo alterado
    /// externamente substitui a versão em memória. Reexecuta a cena se algo mudou.
    /// </summary>
    public async Task ReloadFromDiskAsync()
    {
        var project = _project;
        if (project.IsInMemory) return;

        SyncActiveDocument();

        IReadOnlyList<ScriptDocument> disk;
        try
        {
            disk = project.ReadDocuments();
        }
        catch (IOException)
        {
            // Arquivo ainda sendo gravado por outro processo: tenta de novo em seguida.
            _reloadTimer?.Change(ReloadDebounceMs, Timeout.Infinite);
            return;
        }

        var changed = new List<string>();
        var diskMap = disk.ToDictionary(d => d.FilePath, d => d.Text, StringComparer.OrdinalIgnoreCase);

        foreach (var (file, text) in diskMap)
        {
            if (!_diskTexts.TryGetValue(file, out var known) || known != text)
            {
                changed.Add(file);
                _diskTexts[file] = text;
                _documents[file] = text;
            }
        }

        foreach (var removed in _diskTexts.Keys.Where(k => !diskMap.ContainsKey(k)).ToList())
        {
            changed.Add(removed);
            _diskTexts.Remove(removed);
            _documents.Remove(removed);
        }

        if (changed.Count == 0) return;

        _entryFile = SceneProject.FindEntryFile(_documents.Select(kv => new ScriptDocument(kv.Key, kv.Value)));
        RefreshFileList();

        if (_activeFile == null || !_documents.ContainsKey(_activeFile))
        {
            _activeFile = null;
            string? next = _documents.ContainsKey(_entryFile) ? _entryFile : ProjectFiles.FirstOrDefault();
            if (next != null) SwitchActiveFile(next);
            else GeneratedCSharpCode = string.Empty;
        }
        else if (changed.Contains(_activeFile, StringComparer.OrdinalIgnoreCase))
        {
            _history.Clear();
            GeneratedCSharpCode = _documents[_activeFile];
        }

        _cadViewModel.StatusText = $"↻ Alterado fora do app: {string.Join(", ", changed)}";
        await RunCodeAsync();
    }

    /// <summary>
    /// Mostra no editor onde a feature foi registrada: troca de arquivo (numa cena com vários) e,
    /// para instâncias de peça, rola até a linha do <c>Add(...)</c>.
    /// </summary>
    public void RevealFeature(IFeature? feature)
    {
        if (feature == null) return;
        var origin = FeatureOrigin.Of(feature);
        if (origin == null || string.IsNullOrEmpty(origin.FilePath)) return;

        string file = _project.ToRelativePath(origin.FilePath);
        if (!_documents.ContainsKey(file)) return;
        if (!string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(file);
        }

        if (feature is PartInstance && origin.Line > 0)
        {
            RevealLine = new EditorLineRequest(origin.Line);
        }
    }

    /// <summary>
    /// Seleciona no editor a declaração de um sólido criado dentro do <c>Build()</c> de uma peça
    /// (ver <see cref="PartSourceEditor.FindToolDeclaration"/>); sem ela, abre a declaração do record.
    /// Também destaca a cadeia que produz o sólido e devolve o que a alimenta, para o inspector
    /// saber quais parâmetros da peça afetam este sólido — null quando não dá para rastrear.
    /// </summary>
    public PartSolidInputs? RevealPartTool(string partTypeName, string toolName)
    {
        var location = PartSourceEditor.FindToolDeclaration(CurrentDocuments(), partTypeName, toolName);
        if (location == null)
        {
            GoToPartDefinition(partTypeName);
            _cadViewModel.StatusText = $"{toolName}: declaração não encontrada em {partTypeName} (nome gerado em laço?).";
            return null;
        }
        NavigateTo(location, takeFocus: false);

        PartSolidInputs? traced;
        try
        {
            traced = _partSolidTracer.Trace(CurrentDocuments(), partTypeName, toolName);
        }
        catch (Exception ex)
        {
            // Rastrear é um extra: se a compilação da cena estiver quebrada, navegar até a
            // declaração (acima) já valeu o clique.
            _cadViewModel.StatusText = $"{toolName}: não deu para rastrear a cadeia ({ex.Message}).";
            return null;
        }

        HighlightSolidChain(traced);
        return traced;
    }

    /// <summary>
    /// Parâmetros do record que alimentam um argumento do construtor de um sólido da peça (ex.: o
    /// "radius" de um furo). Null quando não dá para rastrear — é só um extra para as cotas.
    /// Pode rodar fora da UI thread: recebe os documentos já lidos (<see cref="GetSceneDocuments"/>).
    /// </summary>
    public IReadOnlyList<string>? TracePartArgument(IReadOnlyList<ScriptDocument> documents, string partTypeName, string solidName, string constructorParameterName)
    {
        try
        {
            return _partSolidTracer.TraceArgument(documents, partTypeName, solidName, constructorParameterName);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Pinta no editor a declaração do sólido e a de cada coisa que o alimenta (as que estiverem no
    /// arquivo aberto — o da peça, que <see cref="RevealPartTool"/> acabou de abrir).
    /// </summary>
    private void HighlightSolidChain(PartSolidInputs? traced)
    {
        if (traced == null)
        {
            PartSolidSpans = Array.Empty<TextSpan>();
            return;
        }

        string activeFile = _activeFile ?? string.Empty;

        PartSolidSpans = traced.Inputs
            .SelectMany(input => input.Spans)
            .Prepend(traced.Declaration)
            .Where(location => string.Equals(location.FilePath, activeFile, StringComparison.OrdinalIgnoreCase))
            .Select(location => new TextSpan(location.Start, location.Length))
            .Distinct()
            .ToList();
    }

    private IReadOnlyList<TextSpan> _partSolidSpans = Array.Empty<TextSpan>();

    /// <summary>
    /// Trechos do arquivo aberto que formam a cadeia do sólido selecionado (declaração + o que o
    /// alimenta). Vazio quando não há sólido de peça selecionado.
    /// </summary>
    public IReadOnlyList<TextSpan> PartSolidSpans
    {
        get => _partSolidSpans;
        private set { _partSolidSpans = value; OnPropertyChanged(); }
    }

    /// <summary>Seleciona no editor a linha onde uma feature solta foi registrada (AddFeature).</summary>
    public void RevealLooseFeatureLine(IFeature feature)
    {
        var origin = FeatureOrigin.Of(feature);
        if (origin == null || origin.Line <= 0) return;
        RevealFeature(feature);
        _cadViewModel.SidebarTabIndex = CadViewModel.CodeTabIndex;
        RevealLine = new EditorLineRequest(origin.Line);
    }

    private void SwitchActiveFile(string file)
    {
        SyncActiveDocument();
        // Os spans são posições no texto do arquivo anterior; sem limpar, pintariam trechos ao
        // acaso do arquivo novo. Quem navegou até aqui recalcula depois (ver RevealPartTool).
        PartSolidSpans = Array.Empty<TextSpan>();
        _activeFile = file;
        _history.Clear();
        GeneratedCSharpCode = _documents.TryGetValue(file, out var text) ? text : string.Empty;
        OnPropertyChanged(nameof(ActiveFile));
        OnPropertyChanged(nameof(ActiveFileErrorLines));
    }

    private void SyncActiveDocument()
    {
        if (_activeFile != null)
        {
            _documents[_activeFile] = GeneratedCSharpCode;
        }
    }

    /// <summary>Código gerado por ferramentas e pela IA vai sempre para o arquivo de entrada da cena.</summary>
    private void EnsureEntryDocumentActive()
    {
        if (!string.Equals(_activeFile, _entryFile, StringComparison.OrdinalIgnoreCase))
        {
            if (!_documents.ContainsKey(_entryFile)) _documents[_entryFile] = string.Empty;
            SwitchActiveFile(_entryFile);
        }
    }

    private void RefreshFileList()
    {
        var files = _documents.Keys.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        if (files.SequenceEqual(ProjectFiles, StringComparer.OrdinalIgnoreCase)) return;

        ProjectFiles.Clear();
        foreach (var f in files) ProjectFiles.Add(f);
        OnPropertyChanged(nameof(ActiveFile));
    }

    /// <summary>
    /// Grava no disco os arquivos cujo texto difere do último conteúdo lido/gravado. Na cena virtual não
    /// há disco: não faz nada.
    /// </summary>
    private bool SaveDocumentsToDisk()
    {
        if (_project.IsInMemory) return true;
        try
        {
            foreach (var (file, text) in _documents)
            {
                if (_diskTexts.TryGetValue(file, out var known) && known == text) continue;

                // Registra antes de gravar: o watcher verá o próprio arquivo e não o tratará como externo.
                _diskTexts[file] = text;
                string path = _project.ToFullPath(file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _cadViewModel.StatusText = $"✗ Não foi possível salvar a cena: {ex.Message}";
            return false;
        }
    }

    private void StartWatcher()
    {
        if (_project.IsInMemory) return;
        try
        {
            _watcher = new FileSystemWatcher(_project.RootPath, "*.cs")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
            };
            _watcher.Changed += (_, e) => OnDiskChanged(e.FullPath);
            _watcher.Created += (_, e) => OnDiskChanged(e.FullPath);
            _watcher.Deleted += (_, e) => OnDiskChanged(e.FullPath);
            _watcher.Renamed += (_, e) => OnDiskChanged(e.FullPath);
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or PlatformNotSupportedException)
        {
            _cadViewModel.StatusText = $"Aviso: mudanças externas não serão detectadas ({ex.Message})";
        }
    }

    private void OnDiskChanged(string fullPath)
    {
        var project = _project;
        if (project == null || project.IsIgnoredPath(fullPath)) return;

        // Debounce: editores e IAs costumam gravar em várias etapas.
        _reloadTimer ??= new Timer(_ =>
        {
            // Callback de Timer não pode lançar: derrubaria o processo.
            try { _uiInvoker(() => _ = ReloadFromDiskAsync()); }
            catch (Exception ex) { Console.WriteLine("Falha ao agendar recarga da cena: " + ex.Message); }
        });
        _reloadTimer.Change(ReloadDebounceMs, Timeout.Infinite);
    }

    // ---------------------------------------------------------------- Execução

    /// <summary>
    /// Quanto a troca de cena espera pela geometria antes de ir para a tela sem o que falta: o bastante para
    /// uma cena comum entrar inteira, de uma vez, sem aparecer aos pedaços.
    /// </summary>
    private static readonly TimeSpan SceneBuildBudget = TimeSpan.FromMilliseconds(400);

    /// <summary>De quanto em quanto tempo a cena na tela recebe os sólidos que ficaram prontos depois da troca.</summary>
    private static readonly TimeSpan SceneBuildRefreshInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>Conta as execuções: uma que termina de avaliar depois de outra mais nova ter começado não aplica nada.</summary>
    private int _runSequence;

    /// <summary>A construção da geometria da cena na tela (ou prestes a ir); a próxima cena que avaliar bem a cancela.</summary>
    private CancellationTokenSource? _sceneBuild;

    /// <summary>
    /// Executa a cena e troca a que está na tela pela nova. A geometria é construída fora da thread da UI
    /// (<see cref="ISceneMeshManager.PrepareSceneAsync"/>): a troca espera no máximo
    /// <see cref="SceneBuildBudget"/> e o que ainda faltar (ex.: um chanfro por malha num corpo furado, que
    /// leva minutos) entra na tela quando ficar pronto, sem travar a janela nem esconder o resto.
    /// <para>
    /// A construção anterior só é cancelada quando esta cena avalia sem erro: um erro de digitação no meio
    /// não deixa a cena na tela com sólidos que nunca chegam.
    /// </para>
    /// </summary>
    public async Task RunCodeAsync()
    {
        if (_sceneEvaluator == null)
        {
            _cadViewModel.StatusText = "Aviso: Evaluator não configurado.";
            return;
        }

        int run = ++_runSequence;
        _cadViewModel.StatusText = "Avaliando código...";

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        SceneEvaluationResult result;
        {
            SyncActiveDocument();
            if (!SaveDocumentsToDisk()) return;
            var documents = _documents
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => new ScriptDocument(kv.Key, kv.Value))
                .ToList();
            result = await _sceneEvaluator.EvaluateAsync(documents);
        }
        long evaluateMs = stopwatch.ElapsedMilliseconds;

        // Uma execução mais nova começou enquanto esta avaliava: ela decide o que vai para a tela.
        if (run != _runSequence) return;

        if (result.Success)
        {
            _sceneBuild?.Cancel();
            var build = new CancellationTokenSource();
            _sceneBuild = build;
            var cancellation = build.Token;

            // Reaproveita malhas de geometria idêntica da execução anterior (ex.: só uma peça mudou de lugar).
            // Só as que vão aparecer: o resto continua sob demanda, como antes, mas sem perder a geometria
            // que já tem (com a peça isolada, sair do H não reconstrói o modelo inteiro).
            _cadViewModel.StatusText = "Construindo geometria...";
            // Antes da troca, com a cena anterior ainda no sketch: o que nasceu agora fica fora do isolamento do H.
            _cadViewModel.NoteFeaturesBornWhileIsolated(result.Features);
            var visible = _cadViewModel.FeaturesVisibleAfterRun(result.Features);
            var hidden = result.Features.Except(visible).ToList();
            var prepare = _cadViewModel.MeshManager.PrepareSceneAsync(visible, cancellation, hidden);
            if (!prepare.IsCompleted) await Task.WhenAny(prepare, Task.Delay(SceneBuildBudget));
            if (cancellation.IsCancellationRequested) return; // outra cena assumiu durante a espera
            if (prepare.IsCompleted) await prepare; // erro inesperado do kernel sobe, como antes

            _cadViewModel.Sketch.ClearFeatures();
            foreach (var feature in result.Features)
            {
                _cadViewModel.Sketch.AddFeature(feature);
            }
            // As features são todas novas: o isolamento do H (por nome) é reaplicado sobre elas.
            _cadViewModel.ReapplyIsolation();
            // A entidade aberta (duplo clique) também é guardada por nome.
            _cadViewModel.ReapplyOpenEntity();
            // RefreshProfiles já refaz a malha composta e a árvore, uma vez cada.
            _cadViewModel.RefreshProfiles();
            Console.WriteLine($"[Run] avaliação {evaluateMs} ms, geometria/árvore {stopwatch.ElapsedMilliseconds - evaluateMs} ms, {result.Features.Count} feature(s)");
            string done = $"✓ {_project.Name}: {result.Features.Count} feature(s) em {_documents.Count} arquivo(s)";
            _cadViewModel.StatusText = prepare.IsCompleted ? done : BuildingStatus(done);
            SetErrors(Array.Empty<ScriptDiagnostic>());
            RefreshPartTypes();

            // Sem await: quem chamou (inspector, ferramentas, chat) segue com a cena já na tela.
            if (!prepare.IsCompleted) _ = FollowSceneBuildAsync(prepare, cancellation, done, stopwatch);
        }
        else
        {
            string error = (result.ErrorMessage ?? "Erro desconhecido").Replace("\r", "").Replace("\n", " ");
            _cadViewModel.StatusText = $"✗ Erro: {error}";
            Console.WriteLine("Evaluation Error:\n" + result.ErrorMessage);

            var errors = result.Diagnostics.Where(d => d.Severity == ScriptDiagnosticSeverity.Error).ToList();
            if (errors.Count == 0)
            {
                errors.Add(new ScriptDiagnostic(string.Empty, 0, 0, ScriptDiagnosticSeverity.Error, "CAD0000", error));
            }
            SetErrors(errors);
            RefreshPartTypes();
        }
    }

    /// <summary>
    /// Sólidos da cena na tela que voltam a aparecer sem nova execução (sair do isolamento do H). A execução
    /// com a peça isolada só construiu ela; o resto é construído fora da thread da UI, com a mesma espera
    /// curta da troca de cena, e o que ainda faltar entra quando ficar pronto. A próxima cena que avaliar
    /// sem erro cancela, como cancela a construção dela.
    /// </summary>
    public async Task ShowFeaturesAsync(IReadOnlyList<IFeature> features)
    {
        var cancellation = (_sceneBuild ??= new CancellationTokenSource()).Token;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var prepare = _cadViewModel.MeshManager.PrepareFeaturesAsync(features, cancellation);
        if (!prepare.IsCompleted) await Task.WhenAny(prepare, Task.Delay(SceneBuildBudget));
        if (cancellation.IsCancellationRequested) return; // outra cena assumiu durante a espera
        if (prepare.IsCompleted) await prepare;

        _cadViewModel.RefreshProfiles();
        if (prepare.IsCompleted) return;

        string done = _cadViewModel.StatusText;
        _cadViewModel.StatusText = BuildingStatus(done);
        await FollowSceneBuildAsync(prepare, cancellation, done, stopwatch);
    }

    private string BuildingStatus(string done) =>
        $"{done} ⏳ construindo {_cadViewModel.MeshManager.PendingCount} sólido(s) em segundo plano...";

    /// <summary>
    /// Leva para a tela, aos poucos, os sólidos que <paramref name="prepare"/> termina depois da troca de
    /// cena. Para sem mexer em nada quando outra cena assume (<paramref name="cancellation"/>).
    /// </summary>
    private async Task FollowSceneBuildAsync(Task prepare, CancellationToken cancellation, string done, System.Diagnostics.Stopwatch stopwatch)
    {
        var meshes = _cadViewModel.MeshManager;
        int pending = meshes.PendingCount;
        while (!prepare.IsCompleted)
        {
            await Task.WhenAny(prepare, Task.Delay(SceneBuildRefreshInterval));
            if (cancellation.IsCancellationRequested) return;
            if (meshes.PendingCount != pending && !prepare.IsCompleted)
            {
                pending = meshes.PendingCount;
                _cadViewModel.RefreshBackgroundMeshes();
                _cadViewModel.StatusText = BuildingStatus(done);
            }
        }

        try
        {
            await prepare;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _cadViewModel.StatusText = $"✗ Geometria: {ex.Message}";
            return;
        }

        _cadViewModel.StatusText = done;
        // Depois do status: um sólido que não saiu põe o motivo dele na barra (ReportBuildProblems).
        _cadViewModel.RefreshBackgroundMeshes();
        Console.WriteLine($"[Run] geometria em segundo plano terminou em {stopwatch.ElapsedMilliseconds} ms");
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // ---------------------------------------------------------------- Peças: parâmetros, definição e inserção

    private IReadOnlyList<PartTypeInfo> _partTypeInfos = Array.Empty<PartTypeInfo>();
    private string? _selectedPartType;
    private EditorLineRequest? _revealLine;

    /// <summary>Tipos de peça declarados nos arquivos da cena (records que herdam de Part).</summary>
    public ObservableCollection<string> PartTypes { get; } = new();

    public bool HasPartTypes => PartTypes.Count > 0;

    /// <summary>Peça escolhida para o botão "Inserir".</summary>
    public string? SelectedPartType
    {
        get => _selectedPartType;
        set { _selectedPartType = value; OnPropertyChanged(); }
    }

    /// <summary>Linha que o editor deve mostrar (definição de uma peça, chamada de uma instância).</summary>
    public EditorLineRequest? RevealLine
    {
        get => _revealLine;
        private set { _revealLine = value; OnPropertyChanged(); }
    }

    public IReadOnlyList<PartArgument>? ReadPartArguments(PartInstance instance)
    {
        var origin = FeatureOrigin.Of(instance);
        if (origin == null) return null;
        string? source = GetDocumentText(SourceFileOf(origin));
        if (source == null) return null;

        var names = instance.Part.GetParameters().Select(p => p.Name).ToList();
        return PartSourceEditor.ReadArguments(source, origin.Line, names);
    }

    public int CountInstancesFromSameCall(PartInstance instance)
    {
        var origin = FeatureOrigin.Of(instance);
        if (origin == null) return 1;
        return _cadViewModel.Sketch.Features
            .OfType<PartInstance>()
            .Count(other => FeatureOrigin.Of(other) is { } o && o.Line == origin.Line &&
                            string.Equals(o.FilePath, origin.FilePath, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Troca o valor de um parâmetro no código que criou a instância e reexecuta a cena.
    /// Quando a chamada está num laço, todas as instâncias criadas por ela mudam juntas: o
    /// inspector edita o código, não uma cópia solta da peça.
    /// </summary>
    public async Task<string?> SetPartParameterAsync(PartInstance instance, string parameterName, string text)
    {
        var origin = FeatureOrigin.Of(instance);
        if (origin == null) return "Não sei de onde esta instância veio no código.";

        var parameters = instance.Part.GetParameters();
        int index = parameters.Select(p => p.Name).ToList().IndexOf(parameterName);
        if (index < 0) return $"{instance.PartTypeName} não tem o parâmetro {parameterName}.";
        var parameter = parameters[index];

        if (!PartSourceEditor.IsEditableType(parameter.Type))
            return $"Parâmetros do tipo {parameter.Type.Name} só podem ser editados no código.";
        if (!PartSourceEditor.TryParseValue(parameter.Type, text, out var value, out var parseError))
            return parseError;
        if (parameter.Range != null && !parameter.Range.IsValid(value))
            return $"{parameterName} deve ficar entre {FormatInvariant(parameter.Range.Minimum)} e {FormatInvariant(parameter.Range.Maximum)}.";

        string file = SourceFileOf(origin);
        string? source = GetDocumentText(file);
        if (source == null) return $"O arquivo {file} não faz parte da cena aberta.";

        string valueCode = PartSourceEditor.FormatValue(value!);
        string updated;
        try
        {
            updated = PartSourceEditor.SetArgument(source, origin.Line, parameterName, index, valueCode);
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        if (updated == source) return null;

        string instanceName = instance.Name;
        SetDocumentText(file, updated);
        await RunCodeAsync();
        if (HasErrors) return ErrorSummary;

        SelectFeatureByName(instanceName);
        _cadViewModel.StatusText = $"✓ {instance.PartTypeName}.{parameterName} = {valueCode}  ({file}, linha {origin.Line})";
        return null;
    }

    /// <summary>
    /// Troca o valor PADRÃO de um parâmetro no record da peça e reexecuta a cena — então vale para
    /// todas as instâncias, e não só para a que está selecionada (o que
    /// <see cref="SetPartParameterAsync"/> faz). É o caminho usado ao editar um parâmetro a partir
    /// de um sólido do <c>Build()</c>: o furo é da peça, não de uma instância.
    /// </summary>
    public async Task<string?> SetPartTypeParameterDefaultAsync(PartInstance owner, string parameterName, string text)
    {
        var parameter = owner.Part.GetParameters().FirstOrDefault(p => p.Name == parameterName);
        if (parameter == null) return $"{owner.PartTypeName} não tem o parâmetro {parameterName}.";

        if (!PartSourceEditor.IsEditableType(parameter.Type))
            return $"Parâmetros do tipo {parameter.Type.Name} só podem ser editados no código.";
        if (!PartSourceEditor.TryParseValue(parameter.Type, text, out var value, out var parseError))
            return parseError;
        if (parameter.Range != null && !parameter.Range.IsValid(value))
            return $"{parameterName} deve ficar entre {FormatInvariant(parameter.Range.Minimum)} e {FormatInvariant(parameter.Range.Maximum)}.";

        // O arquivo da PEÇA, não o da instância: o FeatureOrigin da instância aponta para a cena.
        var type = PartSourceEditor.FindPartTypes(CurrentDocuments())
            .FirstOrDefault(t => t.Name == owner.PartTypeName);
        if (type == null) return $"Não achei a declaração de {owner.PartTypeName} nos arquivos da cena.";

        string? source = GetDocumentText(type.FilePath);
        if (source == null) return $"O arquivo {type.FilePath} não faz parte da cena aberta.";

        string valueCode = PartSourceEditor.FormatValue(value!);
        string updated;
        try
        {
            updated = PartSourceEditor.SetPartTypeParameterDefault(source, owner.PartTypeName, parameterName, valueCode);
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        if (updated == source) return null;

        SetDocumentText(type.FilePath, updated);
        await RunCodeAsync();
        if (HasErrors) return ErrorSummary;

        // A cena reexecutou: as features são outras. Reencontra o sólido pelo nome para o realce no
        // 3D, o destaque no código e o inspector continuarem apontando para ele.
        _cadViewModel.RestoreSelectedPartSolid();

        _cadViewModel.StatusText =
            $"✓ {owner.PartTypeName}.{parameterName} = {valueCode} em todas as instâncias  ({type.FilePath})";
        return null;
    }

    /// <summary>
    /// Move um sólido do <c>Build()</c> de uma peça reescrevendo a declaração dele no record (ver
    /// <see cref="PartSourceEditor.TranslatePartSolid"/>) e reexecuta. <paramref name="localOffset"/>
    /// está em coordenadas da peça. Devolve o motivo da recusa/erro, ou null.
    /// </summary>
    public Task<string?> MovePartSolidAsync(string partTypeName, string solidName, AvaloniaCadEditor.Domain.ValueObjects.Vector3D localOffset) =>
        EditPartSolidAsync(partTypeName, source =>
            PartSourceEditor.TranslatePartSolid(source, partTypeName, solidName, localOffset.X, localOffset.Y, localOffset.Z));

    /// <summary>
    /// Gira um sólido do <c>Build()</c> de uma peça (ver <see cref="PartSourceEditor.RotatePartSolid"/>) e
    /// reexecuta. Pivô e eixo em coordenadas da peça. Devolve o motivo da recusa/erro, ou null.
    /// </summary>
    public Task<string?> RotatePartSolidAsync(string partTypeName, string solidName,
        AvaloniaCadEditor.Domain.ValueObjects.Point3D localPivot, AvaloniaCadEditor.Domain.ValueObjects.Vector3D localAxis, double degrees) =>
        EditPartSolidAsync(partTypeName, source =>
            PartSourceEditor.RotatePartSolid(source, partTypeName, solidName, localPivot, localAxis, degrees));

    /// <summary>
    /// Espelha um sólido do <c>Build()</c> de uma peça (ver <see cref="PartSourceEditor.MirrorPartSolid"/>) e
    /// reexecuta. Plano em coordenadas da peça. Devolve o motivo da recusa/erro, ou null.
    /// </summary>
    public Task<string?> MirrorPartSolidAsync(string partTypeName, string solidName,
        AvaloniaCadEditor.Domain.ValueObjects.Point3D localPointOnPlane, AvaloniaCadEditor.Domain.ValueObjects.Vector3D localNormal) =>
        EditPartSolidAsync(partTypeName, source =>
            PartSourceEditor.MirrorPartSolid(source, partTypeName, solidName, localPointOnPlane, localNormal));

    /// <summary>
    /// Declara um fillet/chanfro no fim do <c>Build()</c> de uma peça (ver
    /// <see cref="PartBuildFilletEditor.AddFillet"/>) e reexecuta. Faces (normal + ponto) em coordenadas da
    /// peça; vazio = todas as arestas. Devolve o motivo da recusa/erro, ou null.
    /// </summary>
    public Task<string?> AddPartFilletAsync(string partTypeName, AvaloniaCadEditor.Domain.ValueObjects.FilletMode mode, double radius,
        IReadOnlyList<(AvaloniaCadEditor.Domain.ValueObjects.Vector3D Normal, AvaloniaCadEditor.Domain.ValueObjects.Point3D Point)> localFaces) =>
        EditPartSolidAsync(partTypeName, source =>
            PartBuildFilletEditor.AddFillet(source, partTypeName, mode, radius, localFaces));

    private async Task<string?> EditPartSolidAsync(string partTypeName, Func<string, string> edit)
    {
        // O arquivo da PEÇA: a ferramenta não tem FeatureOrigin próprio na cena.
        var type = PartSourceEditor.FindPartTypes(CurrentDocuments())
            .FirstOrDefault(t => t.Name == partTypeName);
        if (type == null) return $"Não achei a declaração de {partTypeName} nos arquivos da cena.";

        string? source = GetDocumentText(type.FilePath);
        if (source == null) return $"O arquivo {type.FilePath} não faz parte da cena aberta.";

        string updated;
        try
        {
            updated = edit(source);
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        if (updated == source) return null;

        SetDocumentText(type.FilePath, updated);
        await RunCodeAsync();
        return HasErrors ? ErrorSummary : null;
    }

    /// <summary>
    /// Quantas instâncias de <paramref name="partTypeName"/> na cena passam
    /// <paramref name="parameterName"/> na própria chamada <c>Add(...)</c> — essas não sentem uma
    /// mudança no valor padrão do record, e o inspector precisa dizer isso.
    /// </summary>
    public (int Overriding, int Total) CountInstancesOverriding(string partTypeName, string parameterName)
    {
        var instances = _cadViewModel.Sketch.Features
            .OfType<PartInstance>()
            .Where(i => i.PartTypeName == partTypeName)
            .ToList();

        int overriding = instances.Count(instance =>
            ReadPartArguments(instance)?.FirstOrDefault(a => a.Name == parameterName)?.Expression != null);

        return (overriding, instances.Count);
    }

    /// <summary>
    /// Aplica <paramref name="edit"/> à chamada (Add/AddFeature) de cada feature, agrupando por
    /// (arquivo, linha) para não repetir a edição quando várias features vêm da mesma linha (ex.:
    /// um laço). Não reexecuta; devolve true se algum código mudou.
    /// </summary>
    /// <param name="bottomUp">
    /// Cópias: processa de baixo para cima, para a instrução inserida por uma cópia não deslocar as
    /// linhas das chamadas que ainda faltam no mesmo arquivo.
    /// </param>
    /// <remarks>
    /// Quem chama não reexecuta quando nada mudou, então cada feature que fica de fora diz o motivo
    /// no status — senão a ferramenta "termina" e a peça simplesmente continua onde estava.
    /// </remarks>
    private bool EditFeatureCalls(IEnumerable<IFeature> features, Func<string, int, string> edit, bool bottomUp = false)
    {
        var problems = new List<string>();
        var origins = new List<(string File, int Line, string Name)>();
        foreach (var feature in features)
        {
            var origin = FeatureOrigin.Of(feature);
            if (origin == null || origin.Line <= 0)
            {
                problems.Add($"não sei de que linha do código '{feature.Name}' veio");
                continue;
            }
            origins.Add((SourceFileOf(origin), origin.Line, feature.Name));
        }

        var unique = origins.DistinctBy(o => (o.File, o.Line));
        var calls = (bottomUp ? unique.OrderByDescending(c => c.Line) : unique).ToList();

        bool changed = false;
        foreach (var (file, line, name) in calls)
        {
            string? source = GetDocumentText(file);
            if (source == null)
            {
                problems.Add($"'{name}' veio de {file}, que não está entre os arquivos abertos da cena");
                continue;
            }
            try
            {
                string updated = edit(source, line);
                if (updated == source)
                {
                    problems.Add($"o código de '{name}' ({file}, linha {line}) não mudou");
                    continue;
                }
                SetDocumentText(file, updated);
                changed = true;
            }
            catch (InvalidOperationException ex)
            {
                problems.Add($"{ex.Message} ('{name}', {file})");
            }
        }

        if (problems.Count > 0)
        {
            _cadViewModel.StatusText = "✗ " + string.Join("; ", problems);
        }
        return changed;
    }

    /// <summary>
    /// Move instâncias de peça reescrevendo o <c>at:</c> da chamada que as criou (uma edição por
    /// chamada, mesmo que ela crie várias instâncias num laço). Não reexecuta; devolve true se
    /// algum código mudou.
    /// </summary>
    public bool MovePartInstances(IEnumerable<PartInstance> instances, AvaloniaCadEditor.Domain.ValueObjects.Vector3D offset) =>
        EditFeatureCalls(instances, (source, line) => PartSourceEditor.TranslateInstance(source, line, offset.X, offset.Y, offset.Z));

    /// <summary>
    /// Gira instâncias de peça em torno de <paramref name="pivot"/>/<paramref name="axis"/>,
    /// reescrevendo o <c>at:</c> da chamada que as criou (mesmo padrão de <see cref="MovePartInstances"/>).
    /// </summary>
    public bool RotatePartInstances(IEnumerable<PartInstance> instances, AvaloniaCadEditor.Domain.ValueObjects.Point3D pivot, AvaloniaCadEditor.Domain.ValueObjects.Vector3D axis, double degrees) =>
        EditFeatureCalls(instances, (source, line) => PartSourceEditor.RotateInstance(source, line, pivot, axis, degrees));

    /// <summary>Espelha instâncias de peça pelo plano dado, reescrevendo o <c>at:</c> (ver <see cref="RotatePartInstances"/>).</summary>
    public bool MirrorPartInstances(IEnumerable<PartInstance> instances, AvaloniaCadEditor.Domain.ValueObjects.Point3D pointOnPlane, AvaloniaCadEditor.Domain.ValueObjects.Vector3D normal) =>
        EditFeatureCalls(instances, (source, line) => PartSourceEditor.MirrorInstance(source, line, pointOnPlane, normal));

    /// <summary>
    /// Copia instâncias de peça: duplica a chamada <c>Add(...)</c> de cada uma e aplica
    /// <paramref name="placeCopy"/> (ex.: <see cref="PartSourceEditor.TranslateInstance"/>) só na cópia.
    /// </summary>
    public bool CopyPartInstances(IEnumerable<PartInstance> instances, Func<string, int, string> placeCopy) =>
        EditFeatureCalls(instances, (source, line) =>
        {
            var (duplicated, copyLine) = PartSourceEditor.DuplicateInstance(source, line);
            return placeCopy(duplicated, copyLine);
        }, bottomUp: true);

    /// <summary>
    /// Apaga instâncias de peça tirando a instrução <c>Add(...)</c> que as criou, achada pela origem (arquivo e
    /// linha) e não pelo nome: o nome automático (<c>Tipo_1</c>) não está escrito no código. Não reexecuta;
    /// devolve true se algum código mudou. O que não dá para apagar sozinho vai para a barra de status.
    /// </summary>
    public bool RemovePartInstances(IEnumerable<PartInstance> instances) =>
        EditFeatureCalls(instances, PartSourceEditor.RemoveInstance, bottomUp: true);

    /// <summary>
    /// Move uma feature solta (registrada por <c>AddFeature(x)</c>, não <c>Add(...)</c>), envolvendo
    /// (ou somando a) um <c>x.Transformed(Placement.Translate(...))</c> — sem reescrever as
    /// coordenadas originais de <c>x</c>. Mesmo padrão de <see cref="MovePartInstances"/>.
    /// </summary>
    public bool MoveLooseFeatures(IEnumerable<IFeature> features, AvaloniaCadEditor.Domain.ValueObjects.Vector3D offset) =>
        EditFeatureCalls(features, (source, line) => PartSourceEditor.TranslateFeature(source, line, offset.X, offset.Y, offset.Z));

    /// <summary>Gira uma feature solta em torno de <paramref name="pivot"/>/<paramref name="axis"/> (ver <see cref="MoveLooseFeatures"/>).</summary>
    public bool RotateLooseFeatures(IEnumerable<IFeature> features, AvaloniaCadEditor.Domain.ValueObjects.Point3D pivot, AvaloniaCadEditor.Domain.ValueObjects.Vector3D axis, double degrees) =>
        EditFeatureCalls(features, (source, line) => PartSourceEditor.RotateFeature(source, line, pivot, axis, degrees));

    /// <summary>Espelha uma feature solta pelo plano dado (ver <see cref="MoveLooseFeatures"/>).</summary>
    public bool MirrorLooseFeatures(IEnumerable<IFeature> features, AvaloniaCadEditor.Domain.ValueObjects.Point3D pointOnPlane, AvaloniaCadEditor.Domain.ValueObjects.Vector3D normal) =>
        EditFeatureCalls(features, (source, line) => PartSourceEditor.MirrorFeature(source, line, pointOnPlane, normal));

    /// <summary>
    /// Copia uma feature solta: acrescenta <c>var nome = x.Transformed(placementCode, name: "nome"); AddFeature(nome);</c>
    /// logo depois da instrução original (ver <see cref="PartSourceEditor.CopyFeature"/>).
    /// </summary>
    public bool CopyLooseFeatures(IEnumerable<IFeature> features, string placementCode) =>
        EditFeatureCalls(features, (source, line) => PartSourceEditor.CopyFeature(source, line, placementCode).Source, bottomUp: true);

    public bool GoToPartDefinition(string typeName)
    {
        var type = PartSourceEditor.FindPartTypes(CurrentDocuments()).FirstOrDefault(t => t.Name == typeName);
        if (type == null)
        {
            _cadViewModel.StatusText = $"Não achei a declaração de {typeName} nos arquivos da cena.";
            return false;
        }

        if (!string.Equals(type.FilePath, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(type.FilePath);
        }
        _cadViewModel.SidebarTabIndex = CadViewModel.CodeTabIndex;
        RevealLine = new EditorLineRequest(type.Line);
        _cadViewModel.StatusText = $"{typeName}: {type.FilePath}, linha {type.Line}";
        return true;
    }

    /// <summary>Acrescenta ao arquivo de entrada uma instância da peça, ao lado do que já existe, e executa.</summary>
    public async Task InsertPartAsync(string? typeName)
    {
        var type = _partTypeInfos.FirstOrDefault(t => t.Name == typeName);
        if (type == null)
        {
            _cadViewModel.StatusText = "Escolha uma peça declarada na cena (record que herda de Part).";
            return;
        }

        await InsertStatementAsync(PartSourceEditor.BuildAddStatement(type, NextFreeX()), type.Name);
    }

    /// <summary>
    /// Insere uma peça escolhida na aba Biblioteca. Da cena, só acrescenta a instância; da biblioteca, copia
    /// antes o arquivo dela e o das dependências para <c>Pecas/</c> (<see cref="PartLibraryImporter"/>), e o
    /// Ctrl+Z desfaz a cópia e a instância juntas.
    /// </summary>
    /// <param name="library">Arquivos da pasta da biblioteca (só usados para item da biblioteca).</param>
    /// <param name="partExpression">A peça como vai no código (<c>new Tipo(...)</c> ou <c>Tipo.Modelo</c>).</param>
    public async Task InsertLibraryPartAsync(PartLibraryItem item, IReadOnlyList<ScriptDocument> library, string partExpression)
    {
        string statement = PartLibraryInsertion.AddStatement(partExpression, NextFreeX());
        if (item.Source == PartLibrarySource.Scene)
        {
            await InsertStatementAsync(statement, item.Name);
            return;
        }

        var import = PartLibraryImporter.Plan(library, CurrentDocuments(), item.Name);
        if (import.Refusal != null)
        {
            _cadViewModel.StatusText = $"✗ {import.Refusal}";
            return;
        }

        string warnings = import.Warnings.Count > 0 ? " ⚠ " + string.Join(" ", import.Warnings) : string.Empty;
        if (import.NewFiles.Count == 0)
        {
            await InsertStatementAsync(statement, item.Name, warnings);
            return;
        }

        EnsureEntryDocumentActive();
        string entry = GeneratedCSharpCode;
        var changes = import.NewFiles
            .Append(new ScriptDocument(_entryFile, PartSourceEditor.InsertTopLevelStatement(entry, statement)))
            .ToList();
        await ApplyCrossFileChangesAsync(changes);
        if (HasErrors)
        {
            _cadViewModel.StatusText = $"✗ {ErrorSummary} (Ctrl+Z desfaz a inserção e a cópia)";
            return;
        }

        SelectInserted(item.Name);
        string copied = string.Join(", ", import.NewFiles.Select(f => f.FilePath));
        _cadViewModel.StatusText = $"✓ Inserido: {statement} — copiado da biblioteca: {copied}{warnings}";
    }

    /// <summary>
    /// "Furar a peça aberta": o vazio entra no <c>Build()</c> da peça aberta como ferramenta da diferença, no
    /// ponto e na direção do clique (<see cref="PartLibraryDrill"/>, gravado pelo
    /// <see cref="AvaloniaCadEditor.Application.EditContext.PartSolidInserter"/>). Vazio da biblioteca que a cena
    /// não tem é copiado para <c>Pecas/</c> antes, e um Ctrl+Z desfaz a cópia e o furo juntos. Na recusa, nada
    /// muda (o vazio não faz sentido solto na cena) e o motivo vai para o status.
    /// </summary>
    public async Task DrillPartFromLibraryAsync(
        AvaloniaCadEditor.Application.EditContext.PartEditContext context, PartLibraryItem item,
        IReadOnlyList<ScriptDocument> library, IReadOnlyDictionary<string, string> values,
        AvaloniaCadEditor.Domain.ValueObjects.Point3D worldPoint, AvaloniaCadEditor.Domain.ValueObjects.Vector3D worldNormal)
    {
        if (PartLibraryDrill.Refusal(item) is { } refusal)
        {
            _cadViewModel.StatusText = $"✗ {refusal}";
            return;
        }
        if (_sceneEvaluator == null)
        {
            _cadViewModel.StatusText = "✗ Evaluator não configurado.";
            return;
        }

        var documents = CurrentDocuments();
        IReadOnlyList<ScriptDocument> copies = Array.Empty<ScriptDocument>();
        string warnings = string.Empty;
        if (item.Source == PartLibrarySource.Library)
        {
            var import = PartLibraryImporter.Plan(library, documents, item.Name);
            if (import.Refusal != null)
            {
                _cadViewModel.StatusText = $"✗ {import.Refusal}";
                return;
            }
            copies = import.NewFiles;
            if (import.Warnings.Count > 0) warnings = " ⚠ " + string.Join(" ", import.Warnings);
            documents = documents
                .Where(d => !copies.Any(c => string.Equals(c.FilePath, d.FilePath, StringComparison.OrdinalIgnoreCase)))
                .Concat(copies)
                .ToList();
        }

        string snippet = PartLibraryDrill.Snippet(item, values, context, worldPoint, worldNormal, PartLibraryDrill.NamesIn(documents));
        var insertion = await new AvaloniaCadEditor.Application.EditContext.PartSolidInserter(_sceneEvaluator, _partMerger)
            .InsertAsync(documents, EntryFile, snippet, context, PartMergeMode.SubtractAsTool);
        if (insertion.Refusal != null)
        {
            _cadViewModel.StatusText = $"✗ {item.Name} não gravado em {context.PartTypeName}: {insertion.Refusal}";
            return;
        }

        var partFile = insertion.Changes[^1].FilePath;
        if (!string.Equals(_activeFile, partFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(partFile);
        }

        var changes = copies
            .Where(c => !insertion.Changes.Any(i => string.Equals(i.FilePath, c.FilePath, StringComparison.OrdinalIgnoreCase)))
            .Concat(insertion.Changes)
            .ToList();
        await ApplyCrossFileChangesAsync(changes);
        if (HasErrors)
        {
            _cadViewModel.StatusText = $"✗ {ErrorSummary} (Ctrl+Z desfaz)";
            return;
        }

        string status = $"✓ {item.Name} {insertion.InsertedName} gravado em {context.PartTypeName} ({partFile})";
        if (copies.Count > 0) status += $" — copiado da biblioteca: {string.Join(", ", copies.Select(c => c.FilePath))}";
        if (!insertion.GeometryVerified) status += " — a cena executa, mas esta geometria não pôde ser comparada com a original";
        if (insertion.Warnings.Count > 0) status += " ⚠ " + string.Join(" ", insertion.Warnings);
        _cadViewModel.StatusText = status + warnings;
    }

    /// <summary>
    /// "Atualizar da biblioteca": o arquivo da cena que declara a peça recebe o texto da biblioteca, e as
    /// dependências que faltarem são copiadas (<see cref="PartLibrarySync.PlanUpdate"/>). Ctrl+Z desfaz.
    /// </summary>
    public async Task UpdatePartFromLibraryAsync(string typeName, IReadOnlyList<ScriptDocument> library)
    {
        var update = PartLibrarySync.PlanUpdate(CurrentDocuments(), library, typeName);
        if (update.Refusal != null)
        {
            _cadViewModel.StatusText = $"✗ {update.Refusal}";
            return;
        }

        await ApplySourceEditAsync(update.NewFiles);
        if (HasErrors)
        {
            _cadViewModel.StatusText = $"✗ {ErrorSummary} (Ctrl+Z volta à versão da cena)";
            return;
        }
        string extra = update.NewFiles.Count > 1 ? $"; copiado também: {string.Join(", ", update.NewFiles.Skip(1).Select(f => f.FilePath))}" : string.Empty;
        string warnings = update.Warnings.Count > 0 ? " ⚠ " + string.Join(" ", update.Warnings) : string.Empty;
        _cadViewModel.StatusText = $"✓ {update.NewFiles[0].FilePath} atualizado a partir da biblioteca (Ctrl+Z desfaz){extra}{warnings}";
    }

    /// <summary>Acrescenta uma instrução ao arquivo de entrada, executa e seleciona a instância nova.</summary>
    private async Task InsertStatementAsync(string statement, string typeName, string statusSuffix = "")
    {
        EnsureEntryDocumentActive();
        string current = GeneratedCSharpCode;

        _history.SaveState(GeneratedCSharpCode);
        GeneratedCSharpCode = PartSourceEditor.InsertTopLevelStatement(current, statement);
        if (_activeFile != null) _documents[_activeFile] = GeneratedCSharpCode;

        await RunCodeAsync();
        if (HasErrors) return;

        SelectInserted(typeName);
        _cadViewModel.StatusText = $"✓ Inserido: {statement}{statusSuffix}";
    }

    private void SelectInserted(string typeName)
    {
        var inserted = _cadViewModel.Sketch.Features.OfType<PartInstance>().LastOrDefault(i => i.PartTypeName == typeName);
        if (inserted != null)
        {
            _cadViewModel.SelectionService.SelectFeature(inserted);
        }
    }

    /// <summary>Mensagem na barra de status (para quem delega ao editor de script, como a aba Biblioteca).</summary>
    public void ReportStatus(string text) => _cadViewModel.StatusText = text;

    /// <summary>Depois de cada execução: os fontes da cena podem ter mudado (a aba Biblioteca relê as peças dela).</summary>
    public event EventHandler? SceneDocumentsChanged;

    private void RefreshPartTypes()
    {
        SceneDocumentsChanged?.Invoke(this, EventArgs.Empty);
        _partTypeInfos = PartSourceEditor.FindPartTypes(CurrentDocuments());
        var names = _partTypeInfos.Select(t => t.Name).Distinct().ToList();
        if (!names.SequenceEqual(PartTypes))
        {
            PartTypes.Clear();
            foreach (var name in names) PartTypes.Add(name);
            OnPropertyChanged(nameof(HasPartTypes));
        }
        if (SelectedPartType == null || !PartTypes.Contains(SelectedPartType))
        {
            SelectedPartType = PartTypes.FirstOrDefault();
        }
    }

    /// <summary>Fontes atuais da cena (com o texto ainda não salvo do editor).</summary>
    private IReadOnlyList<ScriptDocument> CurrentDocuments()
    {
        SyncActiveDocument();
        return _documents
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new ScriptDocument(kv.Key, kv.Value))
            .ToList();
    }

    private string SourceFileOf(SourceOrigin origin) => _project.ToRelativePath(origin.FilePath);

    /// <summary>Caminho de <see cref="SourceOrigin.FilePath"/> no formato de <see cref="GetSceneDocuments"/>.</summary>
    public string ToSceneRelativePath(string path) => _project.ToRelativePath(path);

    private string? GetDocumentText(string file)
    {
        if (string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase)) return GeneratedCSharpCode;
        return _documents.TryGetValue(file, out var text) ? text : null;
    }

    private void SetDocumentText(string file, string text)
    {
        if (string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            _history.SaveState(GeneratedCSharpCode);
            GeneratedCSharpCode = text;
        }
        _documents[file] = text;
    }

    private void SelectFeatureByName(string name)
    {
        var feature = _cadViewModel.Sketch.Features.FirstOrDefault(f => f.Name == name);
        if (feature != null)
        {
            _cadViewModel.SelectionService.SelectFeature(feature);
        }
    }

    /// <summary>X livre à direita do modelo atual, para a peça nova não nascer sobreposta.</summary>
    private double NextFreeX()
    {
        double maxX = double.NegativeInfinity;
        try
        {
            foreach (var feature in _cadViewModel.Sketch.Features)
            {
                if (!feature.IsVisible || feature.IsTransientTool) continue;
                foreach (var v in feature.GetVertices()) maxX = Math.Max(maxX, v.X);
            }
        }
        catch (Exception ex)
        {
            // Só uma heurística de posição: se alguma feature não souber listar vértices, usa a origem.
            Console.WriteLine("Não foi possível medir a cena para posicionar a peça: " + ex.Message);
            return 0;
        }
        return double.IsNegativeInfinity(maxX) ? 0 : Math.Ceiling((maxX + 50) / 10) * 10;
    }

    private static string FormatInvariant(object? value) =>
        value is IFormattable f ? f.ToString(null, System.Globalization.CultureInfo.InvariantCulture) : value?.ToString() ?? "?";

    // ---------------------------------------------------------------- Navegação: F12, Shift+F12, F2

    private string _renameFile = ScriptDocument.DefaultSceneFile;
    private int _renameOffset;
    private bool _isRenaming;
    private string _renameText = string.Empty;
    private string? _renameTitle;
    private string? _renameError;
    private string? _referencesTitle;
    private CodeLocation? _selectedReference;

    /// <summary>Ocorrências do último Shift+F12; clicar numa delas abre o arquivo na linha.</summary>
    public ObservableCollection<CodeLocation> References { get; } = new();

    public bool HasReferences => References.Count > 0;

    public string? ReferencesTitle
    {
        get => _referencesTitle;
        private set { _referencesTitle = value; OnPropertyChanged(); }
    }

    public CodeLocation? SelectedReference
    {
        get => _selectedReference;
        set
        {
            _selectedReference = value;
            OnPropertyChanged();
            if (value != null) NavigateTo(value, takeFocus: true);
        }
    }

    public bool IsRenaming
    {
        get => _isRenaming;
        private set { _isRenaming = value; OnPropertyChanged(); }
    }

    public string RenameText
    {
        get => _renameText;
        set { _renameText = value ?? string.Empty; OnPropertyChanged(); }
    }

    public string? RenameTitle
    {
        get => _renameTitle;
        private set { _renameTitle = value; OnPropertyChanged(); }
    }

    public string? RenameError
    {
        get => _renameError;
        private set { _renameError = value; OnPropertyChanged(); }
    }

    /// <summary>Arquivo mostrado no editor, como a compilação o conhece.</summary>
    private string CurrentFile => _activeFile ?? _entryFile;

    public bool GoToDefinitionAt(int offset)
    {
        var found = _codeNavigator.FindReferences(CurrentDocuments(), CurrentFile, offset);
        if (found == null)
        {
            _cadViewModel.StatusText = "F12: posicione o cursor sobre um nome.";
            return false;
        }
        if (found.Definitions.Count == 0)
        {
            _cadViewModel.StatusText = $"{found.SymbolName} faz parte da API do AvaloniaCad (veja .cad/api.md).";
            return false;
        }

        var target = found.Definitions[0];
        NavigateTo(target, takeFocus: true);
        _cadViewModel.StatusText = $"{found.Kind} {found.SymbolName}: {target.FilePath}, linha {target.Line}";
        return true;
    }

    public int FindReferencesAt(int offset)
    {
        var found = _codeNavigator.FindReferences(CurrentDocuments(), CurrentFile, offset);
        References.Clear();
        _selectedReference = null;
        OnPropertyChanged(nameof(SelectedReference));

        if (found == null)
        {
            ReferencesTitle = null;
            OnPropertyChanged(nameof(HasReferences));
            _cadViewModel.StatusText = "Shift+F12: posicione o cursor sobre um nome.";
            return 0;
        }

        foreach (var occurrence in found.Occurrences) References.Add(occurrence);
        int files = found.Occurrences.Select(o => o.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        ReferencesTitle = $"{found.Occurrences.Count} ocorrência(s) de {found.Kind} {found.SymbolName} em {files} arquivo(s)";
        OnPropertyChanged(nameof(HasReferences));
        _cadViewModel.StatusText = ReferencesTitle;
        return found.Occurrences.Count;
    }

    public bool BeginRenameAt(int offset)
    {
        var found = _codeNavigator.FindReferences(CurrentDocuments(), CurrentFile, offset);
        if (found == null)
        {
            _cadViewModel.StatusText = "F2: posicione o cursor sobre um nome para renomear.";
            return false;
        }
        if (!found.IsInScene)
        {
            _cadViewModel.StatusText = $"{found.SymbolName} faz parte da API do AvaloniaCad e não pode ser renomeado.";
            return false;
        }

        _renameFile = CurrentFile;
        _renameOffset = offset;
        RenameTitle = $"Renomear {found.Kind} {found.SymbolName} ({found.Occurrences.Count} ocorrência(s)) para:";
        RenameText = found.SymbolName;
        RenameError = null;
        IsRenaming = true;
        return true;
    }

    /// <summary>Aplica o nome digitado em todos os arquivos e reexecuta. Retorna o erro, ou null.</summary>
    public async Task<string?> ConfirmRenameAsync()
    {
        if (!IsRenaming) return null;

        RenameResult result;
        try
        {
            result = _codeNavigator.Rename(CurrentDocuments(), _renameFile, _renameOffset, RenameText);
        }
        catch (InvalidOperationException ex)
        {
            RenameError = ex.Message;
            return ex.Message;
        }

        IsRenaming = false;
        RenameError = null;
        if (result.ChangedDocuments.Count == 0) return null;

        foreach (var (file, text) in result.ChangedDocuments)
        {
            SetDocumentText(file, text);
        }
        CloseReferences();
        await RunCodeAsync();
        _cadViewModel.StatusText =
            $"✓ {result.OldName} → {result.NewName}: {result.Occurrences} ocorrência(s) em {result.ChangedDocuments.Count} arquivo(s)";
        return null;
    }

    public void CancelRename()
    {
        IsRenaming = false;
        RenameError = null;
    }

    public void CloseReferences()
    {
        References.Clear();
        ReferencesTitle = null;
        _selectedReference = null;
        OnPropertyChanged(nameof(SelectedReference));
        OnPropertyChanged(nameof(HasReferences));
    }

    /// <summary>
    /// Seleciona no editor um trecho do código apontado pelo app (o número que uma cota mudaria), abrindo o
    /// arquivo dele se for outro. O foco continua onde está.
    /// </summary>
    public void RevealLocation(CodeLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        NavigateTo(location, takeFocus: false);
    }

    /// <summary>
    /// Abre o arquivo da ocorrência (numa cena com vários) e seleciona o nome. <paramref
    /// name="takeFocus"/> só para navegação pedida de dentro do editor (F12, lista de referências):
    /// quem chegou aqui por um clique na cena continua com o foco na cena.
    /// </summary>
    private void NavigateTo(CodeLocation location, bool takeFocus)
    {
        if (!string.Equals(location.FilePath, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            if (!_documents.ContainsKey(location.FilePath)) return;
            SwitchActiveFile(location.FilePath);
        }
        _cadViewModel.SidebarTabIndex = CadViewModel.CodeTabIndex;
        RevealLine = new EditorLineRequest(location.Line, location.Column, location.Length, takeFocus);
    }

    public async Task<string?> MovePartInstanceAsync(PartInstance instance, AvaloniaCadEditor.Domain.ValueObjects.Vector3D offset)
    {
        string instanceName = instance.Name;
        if (!MovePartInstances(new[] { instance }, offset)) return "Não foi possível mover: a chamada Add(...) não foi encontrada.";

        await RunCodeAsync();
        if (HasErrors) return ErrorSummary;
        SelectFeatureByName(instanceName);
        return null;
    }

    public async Task<string?> SetPartInstanceColorAsync(PartInstance instance, string? color)
    {
        string instanceName = instance.Name;
        if (!EditFeatureCalls(new[] { instance }, (source, line) => PartSourceEditor.SetInstanceColor(source, line, color)))
            return null;

        await RunCodeAsync();
        if (HasErrors) return ErrorSummary;
        SelectFeatureByName(instanceName);
        return null;
    }

    public async Task<string?> RenameFeatureAsync(IFeature feature, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0) return "O nome não pode ficar vazio.";
        if (newName == feature.Name) return null;
        if (_cadViewModel.Sketch.Features.Any(f => f != feature && f.Name == newName))
            return $"Já existe um elemento chamado \"{newName}\".";

        var origin = FeatureOrigin.Of(feature);
        if (origin == null || origin.Line <= 0) return "Não sei de onde este elemento veio no código.";
        if (feature is PartInstance instance && CountInstancesFromSameCall(instance) > 1)
            return "Esta linha cria várias instâncias; um nome fixo repetiria em todas. Renomeie no código.";

        string file = SourceFileOf(origin);
        string? source = GetDocumentText(file);
        if (source == null) return $"O arquivo {file} não faz parte da cena aberta.";

        string updated;
        try
        {
            updated = feature is PartInstance
                ? PartSourceEditor.RenameInstance(source, origin.Line, newName)
                : PartSourceEditor.RenameFeature(source, origin.Line, feature.Name, newName);
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        if (updated == source) return null;

        SetDocumentText(file, updated);
        await RunCodeAsync();
        if (HasErrors) return ErrorSummary;
        SelectFeatureByName(newName);
        return null;
    }

    /// <summary>
    /// Converte um sólido solto em peça (ver <see cref="IPartConverter"/>). A cena convertida é
    /// avaliada antes de gravar e só é aplicada se produzir o mesmo sólido. Retorna a mensagem de erro, ou null.
    /// </summary>
    public async Task<string?> ConvertToPartAsync(IFeature feature, string typeName)
    {
        if (_sceneEvaluator == null) return "Evaluator não configurado.";
        if (feature is PartInstance) return "Este elemento já é uma peça.";

        var origin = FeatureOrigin.Of(feature);
        if (origin == null || origin.Line <= 0) return "Não sei de onde este elemento veio no código.";

        var documents = CurrentDocuments();
        var conversion = _partConverter.Convert(documents, SourceFileOf(origin), origin.Line, typeName);
        if (conversion.Refusal != null) return conversion.Refusal;

        var converted = await _sceneEvaluator.EvaluateAsync(conversion.ApplyTo(documents));
        var verdict = PartConversionCheck.Verify(feature, _cadViewModel.Sketch.Features.ToList(), converted, typeName.Trim());
        if (verdict.Problem != null) return verdict.Problem;

        await ApplyExternalChangesAsync(conversion.Changes);
        if (HasErrors) return ErrorSummary;
        SelectFeatureByName(feature.Name);
        _cadViewModel.StatusText = verdict.GeometryVerified
            ? $"✓ {feature.Name} virou a peça {typeName.Trim()} ({conversion.Changes[^1].FilePath})"
            : $"✓ {feature.Name} virou a peça {typeName.Trim()} — a cena executa, mas esta geometria (fillet/extrusão) não pôde ser comparada com a original";
        return null;
    }

    public IReadOnlyList<PartInstance> ScenePartInstances() =>
        _cadViewModel.Sketch.Features.OfType<PartInstance>().ToList();

    public IReadOnlyList<IFeature> SelectedSceneFeatures() =>
        _cadViewModel.Sketch.Features.Where(f => f.IsSelected && f is not WorkPlaneFeature).ToList();

    /// <summary>
    /// Incorpora um sólido solto ao Build() de uma peça existente (ver <see cref="IPartMerger"/>). Como na
    /// conversão, a cena alterada é avaliada antes de gravar e só é aplicada se o sólido continuar no
    /// mesmo lugar do mundo (<see cref="PartMergeCheck"/>). Retorna a mensagem de erro, ou null.
    /// </summary>
    public async Task<string?> MergeIntoPartAsync(IFeature feature, PartInstance target, PartMergeMode mode)
    {
        if (_sceneEvaluator == null) return "Evaluator não configurado.";
        if (feature is PartInstance) return "Este elemento já é uma peça.";

        var origin = FeatureOrigin.Of(feature);
        if (origin == null || origin.Line <= 0) return "Não sei de onde este elemento veio no código.";

        var documents = CurrentDocuments();
        var request = new PartMergeRequest(SourceFileOf(origin), origin.Line, target.PartTypeName, target.Placement,
            (feature as TransformedFeature)?.Placement, mode);
        var merge = _partMerger.Merge(documents, request);
        if (merge.Refusal != null) return merge.Refusal;

        var featuresBefore = _cadViewModel.Sketch.Features.ToList();
        var merged = await _sceneEvaluator.EvaluateAsync(merge.ApplyTo(documents));
        var verdict = PartMergeCheck.Verify(feature, featuresBefore, merged, target.Name);
        if (verdict.Problem != null) return verdict.Problem;

        var warnings = merge.Warnings.Concat(PartMergeWarnings.For(target, featuresBefore)).ToList();
        await ApplyCrossFileChangesAsync(merge.Changes);
        if (HasErrors) return ErrorSummary;
        SelectFeatureByName(target.Name);

        string status = $"✓ {feature.Name} incorporado a {target.PartTypeName} ({merge.Changes[^1].FilePath})";
        if (!verdict.GeometryVerified) status += " — a cena executa, mas esta geometria (fillet/extrusão) não pôde ser comparada com a original";
        if (warnings.Count > 0) status += " ⚠ " + string.Join(" ", warnings);
        _cadViewModel.StatusText = status;
        return null;
    }

    /// <summary>
    /// Grava no <c>Build()</c> da peça aberta um sólido gerado por uma ferramenta em modo autônomo (ver
    /// <see cref="AvaloniaCadEditor.Application.EditContext.PartSolidInserter"/>). Antes de gravar, o arquivo
    /// da peça vira o ativo no editor: é dele o histórico do Ctrl+Z, e assim a extrusão tem desfazer. Se a
    /// peça não aceitar o sólido, ele vai solto para a cena, como antes, e o motivo vai para o status.
    /// </summary>
    public async Task InsertSolidIntoPartAsync(
        AvaloniaCadEditor.Application.EditContext.PartEditContext context, string solidCode, PartMergeMode mode, string? label = null)
    {
        string? refusal;
        if (_sceneEvaluator == null)
        {
            refusal = "Evaluator não configurado.";
        }
        else
        {
            var inserter = new AvaloniaCadEditor.Application.EditContext.PartSolidInserter(_sceneEvaluator, _partMerger);
            var insertion = await inserter.InsertAsync(CurrentDocuments(), EntryFile, solidCode, context, mode);
            refusal = insertion.Refusal;

            if (refusal == null)
            {
                var partFile = insertion.Changes[^1].FilePath;
                if (!string.Equals(_activeFile, partFile, StringComparison.OrdinalIgnoreCase))
                {
                    SwitchActiveFile(partFile);
                }

                await ApplyExternalChangesAsync(insertion.Changes);
                if (HasErrors)
                {
                    _cadViewModel.StatusText = $"✗ {ErrorSummary}";
                    return;
                }

                string what = label ?? (mode == PartMergeMode.SubtractAsTool ? "Corte" : "Extrusão");
                string status = $"✓ {what} {insertion.InsertedName} gravado em {context.PartTypeName} ({partFile})";
                if (!insertion.GeometryVerified) status += " — a cena executa, mas esta geometria não pôde ser comparada com a original";
                if (insertion.Warnings.Count > 0) status += " ⚠ " + string.Join(" ", insertion.Warnings);
                _cadViewModel.StatusText = status;
                return;
            }
        }

        // A peça não aceitou: o sólido (válido também solto, só com literais) vai para a cena.
        AppendCode(solidCode + "\n");
        await RunCodeAsync();
        if (!HasErrors)
        {
            _cadViewModel.StatusText = $"✗ Não deu para gravar em {context.PartTypeName}: {refusal} O sólido ficou solto na cena.";
        }
    }

    /// <summary>
    /// Cortar/Unir com uma peça aberta (ver <see cref="AvaloniaCadEditor.Application.EditContext.PartBooleanOperation"/>):
    /// sólido solto é consumido (sai da cena), outra peça é copiada como sub-peça. Tudo ou nada; na recusa, nada
    /// muda e o motivo vai para o status. O arquivo da peça vira o ativo, e o Ctrl+Z desfaz a cena junto quando
    /// ela também mudou.
    /// </summary>
    public async Task ApplyBooleanToPartAsync(
        AvaloniaCadEditor.Application.EditContext.PartEditContext context, IReadOnlyList<string> operands,
        AvaloniaCadEditor.Domain.Features.BooleanOperationType operation)
    {
        string what = operation == AvaloniaCadEditor.Domain.Features.BooleanOperationType.Subtract ? "Corte" : "União";
        if (_sceneEvaluator == null)
        {
            _cadViewModel.StatusText = "✗ Evaluator não configurado.";
            return;
        }

        var result = await new AvaloniaCadEditor.Application.EditContext.PartBooleanOperation(_sceneEvaluator, _partMerger)
            .ApplyAsync(CurrentDocuments(), EntryFile, context, operands, operation);
        if (result.Refusal != null)
        {
            _cadViewModel.StatusText = $"✗ {what} em {context.PartTypeName} não aplicado: {result.Refusal}";
            return;
        }

        var partFile = result.Changes.First(c => !string.Equals(c.FilePath, EntryFile, StringComparison.OrdinalIgnoreCase)).FilePath;
        if (!string.Equals(_activeFile, partFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(partFile);
        }

        await ApplyCrossFileChangesAsync(result.Changes);
        if (HasErrors)
        {
            _cadViewModel.StatusText = $"✗ {ErrorSummary}";
            return;
        }

        string status = $"✓ {what} com {string.Join(", ", result.InsertedNames)} gravado em {context.PartTypeName} ({partFile})";
        if (result.ChangesScene(EntryFile)) status += "; o sólido solto saiu da cena (Ctrl+Z desfaz os dois arquivos)";
        if (!result.GeometryVerified) status += " — a cena executa, mas esta geometria não pôde ser comparada com a original";
        if (result.Warnings.Count > 0) status += " ⚠ " + string.Join(" ", result.Warnings);
        _cadViewModel.StatusText = status;
    }

    // ---------------------------------------------------------------- Edições geradas pelo app

    public void AppendCode(string codeSnippet)
    {
        EnsureEntryDocumentActive();
        _history.SaveState(GeneratedCSharpCode);

        // O trecho começa numa linha nova: sem isto, ele grudava na última instrução quando o
        // arquivo não terminava em quebra de linha ("...Add(...);var fillet_x = ...").
        string current = GeneratedCSharpCode;
        if (current.Length > 0 && !current.EndsWith('\n'))
        {
            current += current.Contains("\r\n") ? "\r\n" : "\n";
        }

        GeneratedCSharpCode = HoistMovedOperands(current + codeSnippet);
    }

    /// <summary>
    /// Um sólido movido vira <c>AddFeature(x.Transformed(P))</c>; se o código novo (ex.: uma booleana)
    /// passa a usar <c>x</c>, o <c>P</c> sobe para a declaração de <c>x</c> — senão a operação usaria o
    /// sólido na posição original (ver <see cref="PartSourceEditor.HoistTransformedAddFeatures"/>).
    /// </summary>
    private static string HoistMovedOperands(string code)
    {
        try
        {
            return PartSourceEditor.HoistTransformedAddFeatures(code);
        }
        catch (Exception)
        {
            return code;
        }
    }

    public void RemoveCodeForFeature(string variableName)
    {
        EnsureEntryDocumentActive();
        _history.SaveState(GeneratedCSharpCode);
        if (string.IsNullOrWhiteSpace(variableName)) return;

        GeneratedCSharpCode = RoslynFeatureRemover.RemoveFeatureCode(GeneratedCSharpCode, variableName);
    }

    public void MutateCoordinates(IEnumerable<string> rootVariables, AvaloniaCadEditor.Domain.ValueObjects.Vector3D translation)
    {
        EnsureEntryDocumentActive();
        _history.SaveState(GeneratedCSharpCode);
        GeneratedCSharpCode = RoslynCoordinateMutator.MutateCoordinates(GeneratedCSharpCode, rootVariables, translation);
    }

    /// <summary>
    /// Acrescenta uma ou mais ferramentas a uma <c>BooleanFeature</c> já existente no script (ver
    /// <see cref="RoslynBooleanOperandAppender"/>), em vez de encadear uma nova operação em cima do
    /// resultado. Devolve <c>false</c> se o código não estiver num formato reconhecido; nesse caso o
    /// script não é alterado e quem chamou deve cair para o caminho antigo (gerar uma feature nova).
    /// </summary>
    public bool TryAppendBooleanTool(string booleanVar, IReadOnlyList<string> toolVars)
    {
        if (!RoslynBooleanOperandAppender.TryAppendTools(GeneratedCSharpCode, booleanVar, toolVars, out var result))
        {
            return false;
        }

        EnsureEntryDocumentActive();
        _history.SaveState(GeneratedCSharpCode);
        GeneratedCSharpCode = HoistMovedOperands(result);
        return true;
    }

    /// <summary>
    /// Põe o fillet <paramref name="filletVar"/> antes da subtração <paramref name="cutVar"/>, sobre a base
    /// dela (ver <see cref="RoslynFilletBeforeCutInserter"/>). Devolve <c>false</c> sem alterar o script se
    /// o código não estiver num formato reconhecido; quem chamou cai para o fillet depois da subtração.
    /// </summary>
    public bool TryInsertFilletBeforeCut(string cutVar, string baseVar, string filletVar, string filletCode)
    {
        EnsureEntryDocumentActive();
        if (!RoslynFilletBeforeCutInserter.TryInsert(GeneratedCSharpCode, cutVar, baseVar, filletVar, filletCode, out var result))
        {
            return false;
        }

        _history.SaveState(GeneratedCSharpCode);
        GeneratedCSharpCode = result;
        return true;
    }

    /// <summary>
    /// Aplica um código gerado por fonte externa (ex.: o chat de IA) como o script vigente,
    /// preservando o histórico de Undo/Redo, e o executa imediatamente.
    /// </summary>
    public async Task ApplyExternalCode(string code)
    {
        EnsureEntryDocumentActive();
        _history.SaveState(GeneratedCSharpCode);
        GeneratedCSharpCode = code;
        await RunCodeAsync();
    }

    /// <summary>
    /// Aplica de uma vez os arquivos devolvidos pela IA no modo multi-arquivo (cria os que ainda não
    /// existem, ex.: uma peça nova em Pecas/) e reexecuta a cena uma única vez.
    /// </summary>
    public async Task ApplyExternalChangesAsync(IReadOnlyList<ScriptDocument> changes)
    {
        if (changes.Count == 0) return;

        SyncActiveDocument();
        bool created = false;
        foreach (var change in changes)
        {
            created |= !_documents.ContainsKey(change.FilePath);
            SetDocumentText(change.FilePath, change.Text);
        }
        if (created)
        {
            _entryFile = SceneProject.FindEntryFile(_documents.Select(kv => new ScriptDocument(kv.Key, kv.Value)));
            RefreshFileList();
        }
        await RunCodeAsync();
    }

    // ---------------------------------------------------------------- Desfazer de vários arquivos

    /// <summary>
    /// Uma mudança do app em mais de um arquivo (o sólido que sai da cena e entra numa peça). O histórico
    /// comum é do arquivo ativo; esta pilha desfaz os arquivos todos de uma vez, enquanto eles estiverem
    /// exatamente como a mudança os deixou.
    /// </summary>
    private sealed record CrossFileEdit(IReadOnlyDictionary<string, string> Before, IReadOnlyDictionary<string, string> After);

    private readonly Stack<CrossFileEdit> _crossFileUndo = new();
    private readonly Stack<CrossFileEdit> _crossFileRedo = new();

    /// <summary>
    /// Edição pontual do app no fonte (o valor novo de uma cota). Num arquivo só, ele vira o ativo, para o
    /// Ctrl+Z do editor valer; em vários, o Ctrl+Z desfaz todos juntos.
    /// </summary>
    public async Task ApplySourceEditAsync(IReadOnlyList<ScriptDocument> changes)
    {
        if (changes.Count == 0) return;
        if (changes.Count == 1 && !string.Equals(changes[0].FilePath, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            SwitchActiveFile(changes[0].FilePath);
        }
        await ApplyCrossFileChangesAsync(changes);
    }

    /// <summary>Como <see cref="ApplyExternalChangesAsync"/>, mas com um Ctrl+Z que desfaz os arquivos todos juntos.</summary>
    public async Task ApplyCrossFileChangesAsync(IReadOnlyList<ScriptDocument> changes)
    {
        if (changes.Count > 1)
        {
            SyncActiveDocument();
            var before = changes.ToDictionary(c => c.FilePath, c => _documents.TryGetValue(c.FilePath, out var t) ? t : string.Empty,
                StringComparer.OrdinalIgnoreCase);
            var after = changes.ToDictionary(c => c.FilePath, c => c.Text, StringComparer.OrdinalIgnoreCase);
            _crossFileUndo.Push(new CrossFileEdit(before, after));
            _crossFileRedo.Clear();
        }
        await ApplyExternalChangesAsync(changes);
    }

    private bool DocumentsAre(IReadOnlyDictionary<string, string> texts)
    {
        SyncActiveDocument();
        return texts.All(kv => _documents.TryGetValue(kv.Key, out var current) && current == kv.Value);
    }

    private bool TryUndoCrossFile()
    {
        if (!_crossFileUndo.TryPeek(out var edit) || !DocumentsAre(edit.After)) return false;
        _crossFileUndo.Pop();
        foreach (var (file, text) in edit.Before)
        {
            _documents[file] = text;
            if (string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase))
            {
                // O passo que a mudança deixou no histórico do arquivo ativo sai junto, para não sobrar um Ctrl+Z vazio.
                _history.DiscardLastIf(text);
                GeneratedCSharpCode = text;
            }
        }
        _crossFileRedo.Push(edit);
        RunCodeCommand.Execute(null);
        return true;
    }

    private bool TryRedoCrossFile()
    {
        if (!_crossFileRedo.TryPeek(out var edit) || !DocumentsAre(edit.Before)) return false;
        _crossFileRedo.Pop();
        foreach (var (file, text) in edit.After)
        {
            if (string.Equals(file, _activeFile, StringComparison.OrdinalIgnoreCase))
            {
                _history.SaveState(GeneratedCSharpCode);
                GeneratedCSharpCode = text;
            }
            _documents[file] = text;
        }
        _crossFileUndo.Push(edit);
        RunCodeCommand.Execute(null);
        return true;
    }

    public void Undo()
    {
        if (TryUndoCrossFile()) return;
        if (_history.TryUndo(GeneratedCSharpCode, out var previousCode))
        {
            GeneratedCSharpCode = previousCode;
            RunCodeCommand.Execute(null);
        }
    }

    public void Redo()
    {
        if (TryRedoCrossFile()) return;
        if (_history.TryRedo(GeneratedCSharpCode, out var nextCode))
        {
            GeneratedCSharpCode = nextCode;
            RunCodeCommand.Execute(null);
        }
    }
}
