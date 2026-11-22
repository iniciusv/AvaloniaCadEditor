# Cena virtual: a cena do app sem pasta, só na memória

**Status:** Implementado, falta verificar no app · **Data:** 2026-11-21 · **Branch:** `claude/confident-maxwell-yk1mdx`

## Objetivo

Ver e editar peças da biblioteca numa cena que não vai ser salva. Antes, sem pasta aberta, o app ficava
no modo de arquivo único: um script só, sem `Pecas/`. Por isso Inserir uma peça da biblioteca era
recusado (só um aviso na barra de status), e não havia onde editar a cópia antes de mandá-la de volta.

## Decisões

- A cena virtual **substitui** o modo de arquivo único: o app já abre nela, com `Cena.cs` vazio. O
  código ficou com um caminho só (o `_project` do `SceneScriptViewModel` nunca é nulo).
- A biblioteca não ganhou botão: o **Inserir** de sempre copia para `Pecas/` da cena virtual, e o
  "Enviar para a biblioteca (substitui)" grava a edição de volta.
- Sair de uma cena virtual com mudanças **pergunta antes**: abrir ou criar cena, carregar código,
  "Última" e fechar a janela. Foi o primeiro diálogo do app (`IConfirmationService`).
- "Salvar cena em pasta…" grava a cena virtual numa pasta vazia (com `.csproj`, `AGENTS.md`… como a
  Nova cena, mas com os arquivos dela no lugar do exemplo) e passa a trabalhar ali.

## Como ficou

- `SceneProject.InMemory()`: raiz fictícia, nunca tocada, só para `ToRelativePath` devolver os caminhos
  relativos como vieram (`FeatureOrigin.FilePath` já chega relativo, pois o evaluator faz o parse com o
  caminho do documento). Os métodos de disco devolvem vazio, e `ToFullPath` lança.
- `SceneProjectTemplate.PartFile` (o arquivo de peça novo, puro) e `CreateFrom` (cena em pasta a partir
  de documentos). `CreatePartFile` e `Create` passaram a usá-los.
- `SceneScriptViewModel`: `OpenInMemoryScene`, `ReplaceScene` (troca de cena comum à pasta e à virtual),
  `HasInMemoryChanges` (compara com os textos com que a cena nasceu), `ConfirmDiscardInMemoryAsync` e
  `SaveSceneToFolderAsync`. Quem precisa do disco pergunta `IsInMemory`: gravar antes de executar,
  watcher, recarga, criar arquivo, última cena. `IsProjectOpen` deu lugar a `IsSceneOnDisk`.
- `MainWindow.OnClosing` pergunta antes de fechar com mudanças na cena virtual.
- O chat da IA passa sempre o modo multi-arquivo ao `AiContextBuilder`, e reconhece a troca de cena pela
  referência do `SceneProject` (duas cenas virtuais seguidas têm o mesmo nome).

## Testes

`Tests/Scenes/InMemorySceneTests.cs` e, em `Tests/Library/LibraryViewModelTests.cs`, o
inserir-editar-enviar sem pasta.

## Falta

- Verificar no app: abre na cena virtual, inserir da biblioteca, o aviso ao abrir outra cena e ao
  fechar, "Salvar cena em pasta…".
