# Listar e exportar objetos da cena para STL pela linha de comando (para fatiar)

**Status:** Em andamento · **Data:** 2026-12-08 · **Branch:** `feat/linux`

## Objetivo

Exportar **um objeto da cena, pelo nome**, para um STL pronto para o fatiador, **sem abrir a janela**:

```bash
AvaloniaCadEditor.UI list Teste2
AvaloniaCadEditor.UI export Teste2 --nome adaptador_endstop --nome endstop -o ~/fatiar --fino
```

Quem usa: o usuário num terminal, o Claude Code (pelo Bash) e, numa segunda fase, a IA do chat (uma
ferramenta do Harness). Hoje o único caminho é a janela: abrir a cena, selecionar, *Exportar STL*,
escolher o arquivo.

## Situação atual

- `Program.Main` já desvia para o `CheckCommand` (`check [pasta] [--geometry]`) antes de abrir a
  janela. O `check` carrega a cena (`SceneProject.Load`), avalia com o `RoslynSceneEvaluator` e,
  com `--geometry`, constrói cada sólido no `OpenCascadeGeometryKernel`. Nada disso depende da UI.
- `IStlService.ExportAsync(mesh, path)` (porta no Application, implementação em
  `Infrastructure/IO/StlService.cs`) já grava STL binário.
- `CadViewModel.ExportStlCommand` junta as malhas da seleção **em coordenadas do mundo** e as grava
  num arquivo só. Peça girada na montagem sai girada.
- Nomes: sólidos têm `Name` literal e único (§5.2). Instâncias sem `name:` recebem
  `Tipo_N` (`SceneBuilder.NextInstanceName`), também únicos.
- `IGeometryKernel.BuildFeatureMesh(PartInstance)` constrói a `Definition` (local) e aplica o
  `Placement`. A malha local é `BuildFeatureMesh(instance.Definition)`.
- `MeshTransform.Transform(mesh, placement)` já transforma uma malha e inverte o sentido dos
  triângulos quando o placement espelha.

## Decisão: linha de comando, não servidor HTTP

| | Linha de comando | Endpoint HTTP no app aberto |
|---|---|---|
| Sem a janela | sim | não |
| Ciclo de vida, porta, concorrência com a UI | nenhum | o kernel não é thread-safe (§3.1) |
| Custo por chamada | compila a cena (segundos) | a cena já está compilada |

O custo da compilação é pago uma vez por chamada, então `export` aceita **vários nomes** (e
`--todos`). Se um dia valer a pena falar com o app aberto, o mesmo serviço é exposto de outro jeito.

## Arquitetura

```
UI/Cli/ListCommand.cs, ExportCommand.cs  (argumentos, saída texto/JSON, exit code)
  → Application/Export/SceneObjectExportService.cs
       ISceneEvaluator   → features da cena
       SceneObjectCatalog → o que é exportável, com nome/tipo/origem
       IGeometryKernel   → malha (local ou mundo)
       MeshClosureCheck  → arestas abertas (aviso)
       IStlService       → grava
```

Tudo novo no Application fica em `Application/Export/` (ao lado do coletor do COLLADA), atrás das
portas que já existem. Nenhuma seta de dependência muda.

### O que é um "objeto"

Cada feature **de topo** da cena que não é ferramenta (`IsTransientTool`): instâncias de peça e sólidos
soltos. Escondidos (`IsVisible == false`) aparecem no `list` marcados e podem ser exportados pelo nome;
o `--todos` pega só os visíveis. Sólidos dentro de peças (`instancia/solido`) ficam para depois.

### Referencial

- **Peça (`PartInstance`)**, padrão `--local`: a malha da `Definition`, no referencial da peça, como
  ela foi desenhada para ser fabricada. Peça **espelhada** na montagem sai espelhada em X no
  referencial dela, para não trocar a mão (uma peça "esquerda" continua esquerda).
- **Sólido solto**: não tem referencial próprio, sai em coordenadas do mundo.
- `--mundo`: tudo como está na montagem.

O fatiador apoia a peça na mesa de qualquer jeito; o que importa é a orientação, não a posição.

### Resolução da malha

- Padrão: os settings de tesselação do usuário (`JsonTessellationSettingsProvider`), os mesmos da tela.
- `--fino`: deflexão linear ≤ 0,01 mm, angular ≤ 0,1 rad e `ProfileSegments` ≥ 128 (furos e perfis
  circulares viram prismas de 128 lados em vez de 32). A chave do cache (`GeometryKey`) já inclui
  esses campos.
- Chanfros sempre construídos: o kernel novo da CLI tem `SuppressFillets = false`.

### Nome e saída

- Nome exato; na falta, sem diferença de maiúsculas. Nenhum ou mais de um: erro com sugestões
  (nomes que contêm o termo).
- Um arquivo por objeto, `<nome>.stl`, na pasta `-o` (padrão: pasta atual). Sobrescreve.
- Relatório por objeto: arquivo, triângulos, tamanho X×Y×Z em mm, arestas abertas, avisos do kernel
  (`BuildProblems` novos durante a construção).
- `--json` nos dois comandos, para IAs.
- Códigos de saída: 0 ok; 1 erro de cena, nome não achado ou objeto com malha vazia (os outros ainda
  são gravados); 2 uso incorreto ou pasta inválida (o mesmo do `check`).

### Arestas abertas

Malha para impressão tem de ser fechada. `MeshClosureCheck` solda vértices por posição (o tesselador
duplica vértices nas arestas entre faces) e conta arestas usadas por um número de triângulos diferente
de 2, separando **abertas** (um triângulo só: buraco) de **não-manifold** (mais de dois: volumes que se
tocam numa aresta, como a alavanca do `EndstopMecanico` da `Teste2`). Qualquer uma vira **aviso**, não
erro: o fatiador costuma consertar, mas é bom saber antes.

## Etapas

- [x] Plano
- [x] `Application/Export/`: `SceneObjectCatalog` (lista e resolução de nomes), `MeshClosureCheck`,
      `SceneObjectExportService` (listar com e sem geometria, exportar) e relatórios com `Format()`
- [x] `UI/Cli/`: `CliConsole` (o `AttachToParentConsole` sai do `CheckCommand`), `ListCommand`,
      `ExportCommand`, desvio no `Program.Main`
- [x] Testes: catálogo e resolução, arestas abertas, serviço com evaluator e kernel reais (local vs.
      mundo, espelhada, `--fino`, nome ambíguo/inexistente), processo real (`export` grava STL válido)
- [x] ARCHITECTURE.md (§4 linha nova, §8 comandos) e este índice
- [ ] Rodar numa cena real (`Teste2`) e abrir o STL

### Fase 2 (depois)

- [x] Ferramenta do Harness `export_stl` (o `list` já existe como `list_targets`), usando o mesmo serviço
      (`ExportFeaturesAsync`, sobre a cópia de trabalho do turno). Detalhes abaixo
- [ ] Botão da UI passando pelo serviço (exportar no referencial da peça)
- [ ] Sólidos dentro de peças (`instancia/solido`), `--juntar` num arquivo, 3MF

### Ferramenta `export_stl` da IA do chat

- `Harness/Tools/Export/ExportStlTool.cs`: argumentos `targets` (lista; texto com vírgulas também vale, para
  modelos sem tool calling nativo), `all`, `frame` (`local`/`world`) e `fine` (padrão **true**: quem pede
  pelo chat quer imprimir). Responde com o relatório do serviço e avisa quando exportou alterações do turno
  que o usuário ainda não aplicou.
- As dependências vêm da composição (`StlExportSetup`: fábrica de kernel, `IStlService`, settings da tela e
  pasta), porque o Harness não conhece a Infrastructure. Sem o setup, a ferramenta não existe.
- **A pasta é fixa**: `Documentos/AvaloniaCad/STL`, ou `StlExportFolder` no `harness_settings.json`. O modelo
  escolhe os objetos, nunca o caminho, para não gravar onde não deve.
- `IsReadOnly = false`: grava em disco, então não vai para o Inspetor nem para o cache de resultados do laço.
- Kernel novo a cada chamada: o das outras ferramentas constrói na resolução da tela, e o cache por Id de
  forma não separa resoluções.

## Riscos

- **Tempo de compilação** a cada chamada: mitigado com vários nomes por chamada.
- **`_definitionMeshCache` do kernel** é por Id da definição, sem os settings: misturar duas resoluções
  no mesmo kernel devolveria a malha velha. A CLI usa um kernel novo por chamada e uma resolução só.
- **Solda de vértices** por posição arredondada pode juntar vértices muito próximos de peças pequenas;
  a tolerância é 1e-4 mm, muito abaixo do que um fatiador distingue.
