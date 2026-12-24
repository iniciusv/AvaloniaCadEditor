# Arquitetura do AvaloniaCadEditor

Mapa do código para quem vai **alterar o aplicativo** — humano ou IA. Diz onde cada coisa
mora, quais invariantes não podem ser quebradas e onde intervir para cada tipo de mudança.

> **Este arquivo não é sobre o dialeto das cenas.** As regras do CadScript (como escrever
> `Cena.cs` e `Pecas/*.cs`) vivem em [`CadScriptRules.cs`](AvaloniaCadEditor.Application/Ai/CadScriptRules.cs),
> fonte única consumida pelo system prompt, pelo `.cad/api.md` e pelo `AGENTS.md` gerado
> dentro de cada pasta de cena. Se você está editando uma **cena**, leia o `AGENTS.md` dela,
> não este arquivo. Se você está editando o **app**, é aqui.
>
> Índice de toda a documentação, planos de implementação e referências externas: [`docs/README.md`](docs/README.md).

---

## 1. A ideia central

**A cena é um programa C#, e esse programa é a única fonte da verdade.**

Não existe um modelo de documento em memória que o código "exporta". É o contrário: o código
é compilado e executado, e o resultado da execução *é* a cena. Toda interação da UI que muda
geometria é uma **reescrita do código-fonte seguida de reexecução**.

Três consequências que explicam quase todo o resto do repositório:

1. **Ferramentas não constroem geometria.** `ExtrudeCommand`, `SweepCommand`, `BooleanTool`,
   `FilletTool` emitem CadScript pelo evento `CodeGenerated`; quem executa é o editor de script.
2. **O inspector de propriedades é um editor de texto.** `IPartCodeEditor` só tem métodos que
   reescrevem o fonte e reexecutam (`SetPartParameterAsync`, `MovePartInstanceAsync`, …).
   Arrastar uma peça reescreve o `at:` no `.cs`.
3. **Não há "salvar modelo".** Salvar é gravar os `.cs`. Com uma pasta aberta, o disco é a fonte da
   verdade, e um `FileSystemWatcher` recarrega quando uma IA externa escreve na pasta. Sem pasta, a
   cena é **virtual**: os mesmos arquivos (`Cena.cs`, `Pecas/`), só na memória, até "Salvar cena em pasta…".

`FeatureOrigin` (uma `ConditionalWeakTable` preenchida via `CallerArgumentExpression`,
`CallerFilePath` e `CallerLineNumber`) liga cada feature de volta ao arquivo/linha/variável que
a criou. É o que transforma seleção na viewport em navegação no código.

---

## 2. Projetos e regra de dependência

```
Domain  ←  Application  ←  Infrastructure  ←  UI
             ↑
          AiCore

Domain  ←  Analysis  ←  Drafting  ←  UI
              ↑
         Application

Application, Drafting, Analysis, Domain, AiCore  ←  Harness  ←  UI (composição), PromptEval
```

O Harness é a ponta: **nenhum projeto do app o referencia**, e ele não referencia Infrastructure
nem UI (kernel e avaliador chegam pelas portas do Application). `ArchitectureTests`, em
`Harness.Tests`, trava as setas lidas dos `.csproj`.

| Projeto | TFM | Papel |
|---|---|---|
| `AvaloniaCadEditor.Domain` | `net10.0` | Features, perfis, value objects, malha, API `Scene` dos scripts. **Zero dependências.** |
| `AvaloniaCadEditor.Application` | `net10.0` | Ferramentas, serviços de cena, mutadores Roslyn, camada de IA. **Zero referências a Infrastructure.** |
| `AvaloniaCadEditor.Infrastructure` | `net10.0` x64 | OCCT (`OcctNet.Wrapper`), Roslyn evaluator/navigator, reconstrução, STL, settings JSON. |
| `AvaloniaCadEditor.UI` | `net10.0` x64 | Avalonia 12 + Silk.NET OpenGL, ViewModels, render passes, CLI `check`. |
| `AiCore` | `net10.0` | Cliente LLM e `IAiProtocol`, sem dependências externas (BCL só). **Também é uma pasta de cena** (ver §7). |
| `AvaloniaCadEditor.Analysis` | `net10.0` | Análise de modelo, pura: `FactExtractor` (o **único** percurso da árvore que acumula `Placement`s → `PrimitiveFact`s com papel e nome estável) e `RelationAnalyzer` (alinhamentos, quase-alinhamentos, coaxiais, padrões com passo, planos de simetria). **Só depende do Domain.** Consumida pelo desenho e pelas guias de referência. |
| `AvaloniaCadEditor.Drafting` | `net10.0` | Desenho técnico da peça isolada: projeta os fatos numa vista padrão, escolhe as cotas com hierarquia e as encaixa em fileiras. Depende de Domain e Analysis; a UI o consome (`UI/Drafting/`) e o core não depende dele. |
| `AvaloniaCadEditor.Harness` | `net10.0` | Harness de ferramentas da IA: laço de agente, papéis Editor/Inspetor, `ICadTool`s de consulta/edição/verificação, vista em texto (HLR em CPU), fallback de tool calling em texto. Detalhes em [`Harness/README.md`](AvaloniaCadEditor.Harness/README.md). |
| `AvaloniaCadEditor.PromptEval` | `net10.0` | Console que compara perfis de pré-prompt, modelos, endpoints e modo com/sem ferramentas sobre casos fixos, com checks textuais e geométricos. Detalhes em [`PromptEval/README.md`](AvaloniaCadEditor.PromptEval/README.md). |
| `AvaloniaCadEditor.Tests` | `net10.0` | xunit + FluentAssertions + Moq. Testes do app. |
| `AvaloniaCadEditor.Harness.Tests` | `net10.0` | Testes do Harness + `ArchitectureTests` (sentido das referências entre projetos). |

**A regra:** a seta nunca inverte. `Application` não conhece `Infrastructure` — é por isso que o
kernel geométrico pôde ser trocado três vezes sem tocar em regra de negócio nem em UI (ver
[`GEOMETRY_KERNEL_HISTORY.md`](GEOMETRY_KERNEL_HISTORY.md)). **Não quebre isso.** Se precisar de
uma capacidade nova de infraestrutura em `Application`, declare a interface em
`Application/Interfaces/` e implemente em `Infrastructure/`.

Hoje a `UI` referencia `Infrastructure` diretamente em 4 arquivos. Dois são legítimos
(`App.axaml.cs` e `Cli/CheckCommand.cs`: composição e CLI); os outros dois são a dívida
registrada em §6.2.

---

## 3. Os quatro fluxos

### 3.1 Executar a cena

```
SceneScriptViewModel.RunCodeAsync()
  → SaveDocumentsToDisk()                      (com pasta: disco é a verdade; cena virtual: não grava)
  → ISceneEvaluator.EvaluateAsync(documents)
      RoslynSceneEvaluator: CSharpCompilation → AssemblyLoadContext colecionável
      (as peças, arquivos sem top-level statements, vêm de um assembly em cache: ScenePartsLibrary)
      → executa o entry point dentro de SceneHost.Begin(builder)
      → Scene.AddFeature/Add alimentam o SceneBuilder
  → MeshManager.PrepareSceneAsync(visíveis)    (fora da thread da UI; preserva cache por fingerprint)
  → Sketch.ClearFeatures() + AddFeature(...)
  → CadViewModel.RefreshProfiles()             (refaz malha composta + árvore, só acha cache)
```

A cena antiga continua na tela enquanto a nova é construída, mas só por um instante (`SceneBuildBudget`):
depois disso a cena nova entra sem os sólidos que faltam, e cada um aparece quando fica pronto. Até lá
ele é **pendente** no `SceneMeshManager`: a malha composta o deixa de fora e o pick não o acha, em vez
de construí-lo na thread da UI. Só o que vai aparecer é construído: com uma peça isolada (H), o resto da
cena vai como `hidden` e o kernel mantém a malha por geometria dele (`RetainGeometry`), e sair do H o
constrói em segundo plano (`PrepareFeaturesAsync`), do mesmo jeito. A construção só é cancelada quando outra execução avalia sem erro
(`IGeometryKernel.BuildCancellation`, conferido a cada sólido e a cada aresta de chanfro). O kernel não
é thread-safe: toda chamada a ele passa pelo lock do `SceneMeshManager`, e os caches de malha são
concorrentes para que desenho e pick na UI não esperem por uma construção longa. Um `catch` no kernel
**não pode engolir `OperationCanceledException`**: a booleana de cima seguiria sem o operando e o
sólido errado iria para o cache por fingerprint.

### 3.2 Uma ferramenta "cria" geometria

```
clique na viewport
  → ViewportInputHandler → CadViewModel.OnPointerPressed
  → ICommandTool.OnMouseDown
  → tool emite CodeGenerated(snippet)          via FeatureCodeGenerator
  → CadViewModel.CurrentTool_CodeGenerated
  → SceneScriptViewModel.AppendCode(snippet)
  → RunCodeAsync()                             → volta ao fluxo 3.1
```

**Com uma peça aberta** (duplo clique numa instância, `CadViewModel.EditContext`), o Extrude desvia: gera
o sólido autônomo (`ExtrusionTarget.Standalone`, só literais) e o entrega por `SolidForPartRequested` a
`SceneScriptViewModel.InsertSolidIntoPartAsync`. O `PartSolidInserter` compõe o trecho com a cena só em
memória, usa o `IPartMerger` para levá-lo ao `Build()` em coordenadas locais e o `PartMergeCheck` para
conferir. Só o arquivo da peça muda, e ele vira o ativo no editor para o Ctrl+Z valer. Se a peça recusar, o
sólido vai solto para a cena, como antes.

Só 4 das 14 ferramentas emitem código (Extrude, Sweep, Boolean, Fillet). As ferramentas de
sketch (linha, círculo, polígono, trim, extend, offset, move, rotate, select, workplane)
declaram o evento `CodeGenerated` mas nunca o disparam — daí os 11 avisos CS0067 no build.

### 3.3 Editar um parâmetro pelo inspector

```
PropertyInspectorViewModel
  → IPartCodeEditor.SetPartParameterAsync(instance, nome, texto)
  → PartSourceEditor (Roslyn: árvore sintática + edição pontual de texto)
  → RunCodeAsync()
```

A edição é **sintática e pontual**: formatação, comentários e lógica escrita à mão sobrevivem.
`PartArgument.IsEditable` é falso quando o valor no código não é um literal que o app possa
reescrever sem perder lógica.

### 3.4 Construir a malha (e os três caches)

```
ISceneMeshManager.GetFeatureMesh / BuildCompositeMesh
  → IGeometryKernel.BuildFeatureMesh
      ├─ _meshByGeometry[FeatureFingerprint + tesselação]   ← sobrevive à reexecução
      ├─ _definitionMeshCache[Id da definição da peça]      ← por execução
      └─ BuildShape → _shapeCache[IFeature.Id] (B-Rep OCCT) ← por execução
         → OcctTessellator.Tessellate
```

| Cache | Chave | Sobrevive a reexecução? |
|---|---|---|
| `_shapeCache` (B-Rep) | `IFeature.Id` | não |
| `_definitionMeshCache` | `Id` da definição | não |
| `_meshByGeometry` | `FeatureFingerprint` + settings | **sim** |

`FeatureFingerprint` é tipo + parâmetros geométricos + filhos, **sem Id e sem nome**. Como cada
execução cria Ids novos, é só ela que permite mover uma peça sem refazer booleana e tesselação
de todo o resto. Falha segura: fingerprint `null` = sem cache, nunca cache errado.

---

## 4. Onde intervir

| Quero… | Mexa em | Lembre de |
|---|---|---|
| **Adicionar um tipo de feature** (ex.: `LoftFeature`) | `Domain/Features/XFeature.cs` | ver §5.1 — são **7** pontos obrigatórios |
| Adicionar uma ferramenta interativa | `Application/Commands/XCommand.cs` + comando no `CadViewModel` + botão no `MainWindow.axaml` + `Resources/Strings.cs` | a ferramenta **emite código**, não constrói geometria |
| Mudar como uma feature vira sólido | `Infrastructure/OpenCascade/OpenCascadeGeometryKernel.cs` → `BuildShape` | registre falha com `ReportProblem`, não lance para fora |
| Mudar o chanfro/arredondamento (`FilletFeature`) | `Infrastructure/OpenCascade/OcctFilletBuilder.cs`, `Domain/Mesh/ArcEdgeFinder.cs` | o wrapper OCCT não tem chanfro B-Rep: fora de caixa e cilindro, o caminho é **por malha**. Arcos reconhecidos (boca de furo, ressalto, canto arredondado) viram um anel revolvido cada, cortados em lote; as retas, um prisma cada, até `MaxEdgeCuts` (acima disso o sólido sai sem chanfro, com aviso em `BuildProblems`). Toda booleana passa pela conferência de caixa e volume de `TryCutKeepingSolid`, com as duas caixas medidas sobre a tesselação (o OCCT mede pelo polígono quando há triângulos); aresta que fica sem corte vira aviso |
| Mudar a tesselação / arestas | `Infrastructure/OpenCascade/OcctTessellator.cs`, `Domain/Settings/TessellationSettings.cs` | settings novos entram em `GeometryKey()` |
| Mudar o código gerado pelas ferramentas | `Application/Services/FeatureCodeGenerator.cs` | respeite a regra de sólidos rastreáveis (§5.2) |
| Mudar o que as ferramentas gravam dentro de uma peça aberta (duplo clique) | `Application/EditContext/PartSolidInserter.cs`, `Application/EditContext/PartEditContext.cs`, `CadViewModel.EditContext` | o sólido chega no mundo e só com literais (`ExtrusionTarget.Standalone`: nada de `Push/Pull` nem `LinkedWorkPlane`, que leem variáveis da cena). A reescrita mundo → local é a do `IPartMerger`; não crie outra. Extrude e Sweep passam por aqui. Plano: `docs/planos/2026-11-07-modelar-na-peca-isolada.md` |
| Mudar Cortar/Unir com uma peça aberta | `Application/EditContext/PartBooleanOperation.cs`, `BooleanTool.LockedBase`/`IntoPart`, `SceneScriptViewModel.ApplyBooleanToPartAsync` | a base é a peça. Sólido solto é **consumido** (sai da cena pelo `IPartMerger`), outra peça é **copiada** como sub-peça (`new Tipo(...).Instance("x", at:)`, posição por `Application/Scenes/PlacementSource.cs`). Tudo ou nada, cada operando conferido pelo `PartMergeCheck`. Mudança em dois arquivos vai por `ApplyCrossFileChangesAsync`, cujo Ctrl+Z desfaz os dois juntos. Plano: `docs/planos/2026-11-07-booleana-e-sweep-na-peca-aberta.md` |
| Editar o fonte da cena a partir da UI | `Application/Scenes/PartSourceEditor.cs` ou um `Roslyn*` em `Application/Services/` | edição sintática pontual, nunca reescrita do arquivo |
| Mudar como a cena é compilada e executada | `Infrastructure/Scripting/RoslynSceneEvaluator.cs`, `Infrastructure/Scripting/ScenePartsLibrary.cs` | as peças compilam à parte, em cache pelo conteúdo, e a cena (`CadScene_Entry`) as enxerga por `InternalsVisibleTo`. Na dúvida (erro, peça que usa tipo da cena, CS0436), compila tudo junto como antes: o resultado tem de ser o mesmo da compilação única. Campo estático de peça sobrevive entre execuções |
| Mudar a conversão de sólido solto em peça | `Infrastructure/Scripting/RoslynPartConverter.cs` (atrás de `IPartConverter`), `Application/Scenes/PartConversionCheck.cs` | puro: não grava nem executa. O `SceneScriptViewModel.ConvertToPartAsync` avalia a cena convertida e só aplica se o `FeatureFingerprint` do sólido não mudar. Literais continuam literais; só variáveis que ficam na cena viram parâmetros |
| Mudar o que a IA vê | `Application/Ai/Context/AiContextBuilder.cs` | o motivo de cada arquivo é rastreável (`AiContextReason`) |
| Mudar o que a IA pode escrever | `Application/Ai/Context/AiEditScopePolicy.cs` | só arquivos no escopo + peça nova em `Pecas/` |
| Mudar as regras do dialeto | `Application/Ai/CadScriptRules.cs` | fonte **única**: prompt + `.cad/api.md` + `AGENTS.md`. Há teste que falha se divergirem |
| Mudar o que conta como código editável (sólidos rastreáveis, coordenada calculada, parâmetros demais…) | `Application/Ai/CadScriptEditabilityLint.cs` | puro e sintático. **Erros** (sólido em laço/LINQ, nome calculado ou repetido) derrubam a resposta da IA em qualquer perfil (`CadScriptValidator`) e saem como CAD0200 no `check`; **avisos** de estilo só voltam à IA no perfil `editavel` (`EditabilityStyleFeedback`, uma rodada, só os avisos que o arquivo não tinha) e saem como CAD0201 com `check --estilo` |
| Adicionar exemplo few-shot para a IA | `Application/Ai/Prompts/CurrentPromptProfile.Examples` | há teste que compila e executa **cada** exemplo de **cada** perfil |
| Testar outra estratégia de pré-prompt | novo `ICadScriptPromptProfile` em `Application/Ai/Prompts/`, registrado em `CadScriptPromptProfiles` | o perfil `atual` é congelado por golden (`Tests/Ai/Golden`); compare perfis com `AvaloniaCadEditor.PromptEval` |
| Mudar o cliente HTTP da LLM (corpo da requisição, `tool_calls`, campo de reasoning) | `AiCore/Services/LlmClient.cs`, `AiCore/Services/LlmResponseParser.cs`, `AiCore/Models/` | AiCore é só BCL e não referencia nenhum projeto (`ArchitectureTests`). Particularidades de cada servidor em `docs/referencias/` |
| Mudar os perfis de endpoint (DeepSeek, Ollama, LM Studio…) | `Domain/Settings/AiEndpointProfile.cs`, `Domain/Settings/AiSettingsMigration.cs`, `Application/Ai/AiEndpointOptions.cs`, `Infrastructure/Settings/JsonAiSettingsProvider.cs` | `ai_settings.json` antigo passa pela migração; o PromptEval (`--endpoints`) usa os mesmos perfis do chat |
| Adicionar uma ferramenta da IA (tool calling) | `Harness/Tools/{Query,Edit,Verify,Export}/XTool.cs` (implemente `ICadTool`) + `Harness/Tools/ToolRegistry.Default` | ferramenta **fina**: valida argumentos, delega a um serviço e formata. Números em `InvariantCulture`, formato `0.###`, saída determinística (`Harness/Views/TextFormat.cs`). Ferramenta que precisa de Infrastructure (gravar arquivo, kernel próprio) recebe as dependências da composição e entra na sessão como a `InspectTool`, fora do `Default` (ex.: `export_stl`). `IsReadOnly` falso para quem tem efeito fora da cópia de trabalho: fica fora do Inspetor e do cache do laço |
| Mudar o laço de agente ou os limites de passos/tempo | `Harness/Agents/AgentLoop.cs`, `AgentLimits.cs`, `HarnessChatSession.cs` | limites diferentes para endpoint remoto e local (`AgentLimits.Remote`/`Local`) |
| Mudar papéis (Editor/Inspetor) e a configuração do harness | `Harness/Roles/`, `Harness/Agents/InspectorAgent.cs`, `Harness/HarnessSessionFactory.cs` | config própria em `harness_settings.json`, separada do `ai_settings.json` do app |
| Mudar a vista em texto que a IA "enxerga" | `Harness/Views/` (`ProjectionBasis`, `HiddenLineProjector`, `WireframeReport`), `Harness/Inspection/SceneInspectionService.cs` | algoritmos puros, sem I/O nem estado. Só sobem para Domain/Drafting quando houver um **segundo consumidor** no app (regra no README do Harness) |
| Adicionar ou mudar uma skill do harness (modo que se liga e desliga, ex.: questionar antes de editar) | `Harness/Skills/SkillRegistry.cs` (`Default`), `UI/ViewModels/Harness/SkillToggleViewModel.cs` | skill é só texto, sem ferramenta nem código. Ligada, vai no system prompt; `/id` no começo do pedido a usa num turno só. O id fica gravado no `harness_settings.json`: renomear desliga a skill para quem a tinha ligado |
| Suportar servidor sem tool calling nativo | `Harness/Protocol/TextToolProtocol.cs` | fallback em bloco ```` ```tool ````; a detecção do suporte também mora aqui |
| Mudar como o chat liga o harness / o rastro das ferramentas na UI | `UI/App.axaml.cs` (único ponto que instancia o Harness), `UI/ViewModels/Harness/`, `UI/ViewModels/AiChatViewModel.cs` | a UI é o único projeto do app que conhece o Harness |
| Adicionar um caso ou um check ao PromptEval | `PromptEval/Cases/fixtures/<nome>/case.json` + `files/`; checks em `PromptEval/CaseChecks.cs` e `PromptEval/GeometryChecks.cs` | antes de gravar `solidBounds`/`solidPoints`, confira a posição esperada com `--dry-run --cases-dir <cópia com a resposta>` |
| Mudar a renderização | `UI/Controls/Rendering/*RenderPass.cs` (implemente `IRenderPass`) | registre em `SilkViewportControl._renderPasses` |
| Mudar o modo wireframe (linhas ocultas tracejadas) | `UI/Controls/Rendering/WireframeRenderPass.cs`, `WireframeEdgeShader.cs`, `WireframeGeometry.cs` | quem entra no frame e com que cor vem de `SolidRenderables`, compartilhado com o sombreado. As arestas e silhuetas são calculadas sob demanda pelo `EdgeDetector`, só para as malhas exibidas no modo: a mudança é só visual e não acrescenta nada à `TriangleMesh` |
| Mudar o referencial da peça isolada (H) | `Application/Isolation/PartFrameResolver.cs`, `Domain/ValueObjects/PartFrame.cs`, `Domain/Entities/CameraState.cs` (`Roll`, `LookFrom`), `CadViewModel.ToggleIsolateSelection`/`ReapplyIsolation` | só visual: a grade e as vistas usam o referencial, o código continua em mundo. Qualquer peça posicionada (girada em qualquer eixo) tem referencial; a câmera acompanha com uma rolagem além do azimute/elevação orbital, que `Orbit` sempre zera. O isolamento é guardado **por nome** e reaplicado em `RunCodeAsync`, porque cada execução recria as features |
| Mudar o que a análise enxerga (primitivas, papéis, nomes) | `AvaloniaCadEditor.Analysis/FactExtractor.cs` | é o único percurso da árvore com `Placement`: não crie outro. Feature nova → um `case` aqui |
| Mudar as relações inferidas (simetria, padrões, coaxiais, alinhamentos) | `AvaloniaCadEditor.Analysis/RelationAnalyzer.cs` | 3D e sem vista; serve ao desenho **e** às guias. Simetria exige pares de mesmo tipo e tamanho |
| Mudar quais cotas o desenho escolhe | `AvaloniaCadEditor.Drafting/DimensionPlanner.cs` (hierarquia: 1 cadeias e tamanhos, 2 localização, 3 totais) e `DimensionLayout.cs` (fileiras por intervalos) | as medidas vêm dos **parâmetros** das features, não da malha: o OCCT não expõe arestas analíticas e furos são prismas de 32 lados |
| Mudar como as cotas aparecem / o modo "Cotar" | `UI/Drafting/` (`DraftingViewModel`, `DraftingRenderPass`, `DraftingLabelsOverlay`) | cotas manuais vivem só na sessão, por Id de âncora (`furo_x.centro`); só desenham com câmera ortho na vista escolhida |
| Mudar o que acontece ao selecionar uma cota (o que ela mede, os números do código que a mudam, aplicar um valor novo) | `Application/Levers/` e os arquivos listados na §9 | **funcionalidade congelada (§9)**: não leia nem estenda ao trabalhar em outra coisa. Como funciona e onde retomar: `docs/planos/2026-11-10-cota-alavancas.md` |
| Mudar quando o desenho esconde cotas (densidade) | `AvaloniaCadEditor.Drafting/DensityPolicy.cs` (limites em `DraftingOptions`), `DimensionCrossings.cs` | esconde por lado: localização (nível 2) primeiro, depois as cadeias que mais cruzam; totais, chamadas e níveis forçados pela legenda (`UI/Drafting/DraftingLegend`) nunca |
| Mudar como peças aninhadas aparecem no desenho | `Analysis/FactExtractor` (marca `PrimitiveFact.Component`), `RelationAnalyzer.Components`, `Drafting/DimensionPlanner` (`ComponentMarks`, `ComponentCallouts`) | toda `.Instance(...)` é caixa-preta: cotada pelo eixo, com chamada pelo `Part.DrawingLabel` (ou tipo + enums); as medidas internas são da sub-peça |
| Mudar as guias de referência | `Application/ReferenceGuides/ReferenceGuideService.cs` | é só apresentação sobre `Analysis`: a análise em si muda no `RelationAnalyzer` |
| Mudar como o esboço vira regiões (o que divide o quê) | `Application/Services/SketchRegionFinder.cs`, `Application/Services/ProfileRecognitionService.cs`, `Domain/Profiles/PolygonTriangulator.cs` | linhas e círculos do mesmo plano formam **um** arranjo, e as regiões são as faces dele. Círculo que cruza algo em 2+ pontos vira arcos (polilinha de `ArcSegmentsPerTurn` lados): a região sai `PolygonProfile` e extruda como prisma. Círculo que não cruza nada continua `CircleProfile`. Região pode ser côncava: o preenchimento é por orelhas, não em leque. Círculo dentro de uma região sem tocá-la ainda não vira furo. Regiões **vizinhas** marcadas com Ctrl viram um sólido só, do contorno da união (`Application/Services/SketchRegionMerger.cs`, chamado pelo `FeatureCodeGenerator` na extrusão e na seção do Sweep): nada de booleana de sólidos que só se encostam. União com buraco ou que só se toca num ponto fica como antes, um sólido por região |
| Mudar seleção / hover / pick | `UI/ViewModels/CadViewModel.cs` (hover com timer, ciclo TAB), `UI/Controls/Input/`, `Application/EditContext/SelectionLevels.cs` | não há seletor Sólido/Face/Aresta: o **nível** decide (cena: sólidos; entidade aberta com duplo clique: faces e vazios dela; esboço: linhas e regiões, por cima do nível de baixo, que pega o clique fora delas: `SolidSelectionMode`). O Esc sai um nível (ferramenta → seleção → esboço → entidade). Seleção (`Raycast3D`) ≠ referência (`RaycastReference`: duplo clique, plano de trabalho, snap), que vê a cena toda. O plano de trabalho sai de uma face pelo W ou pelo 1º clique de L/C/G ao entrar no esboço (`CadViewModel.TryStartDrawingOnFace`), sem abrir a entidade |
| Mudar a biblioteca de peças (aba Biblioteca: catálogo, inserir copiando para a cena, miniaturas, enviar/atualizar, citar no chat, furar a peça aberta com um vazio) | `AvaloniaCadEditor.Application/Library/` (`PartLibraryCatalog`, `PartLibraryDrill`, `PartLibraryImporter`, `PartLibraryInsertion`, `PartLibrarySync`, `PartThumbnailService`, `ThumbnailRasterizer`), porta `AvaloniaCadEditor.Application/Interfaces/IPartLibraryStore.cs`, disco em `AvaloniaCadEditor.Infrastructure/Library/DiskPartLibraryStore.cs`, tela em `AvaloniaCadEditor.UI/ViewModels/LibraryViewModel.cs` e `AvaloniaCadEditor.UI/Views/LibraryView.axaml` | o catálogo é o próprio código (subpasta, `<summary>`, construtor, propriedades estáticas), lido só pela sintaxe. Inserir **copia** o `.cs` e o fecho de dependências para `Pecas/` e nunca sobrescreve: a cena não guarda caminho para a biblioteca. A miniatura usa um kernel **próprio** em segundo plano (o da UI não é thread-safe) e cache por hash do conteúdo, fora da pasta da biblioteca. A cópia da cena e a da biblioteca se ligam pelo **nome do tipo**, sem cabeçalho: "alterada" é texto diferente. Peça citada no chat entra no contexto com o motivo `Library`, no caminho onde a cópia ficaria, em `Pecas/`, e é copiada ao aplicar só se a resposta a usar (`PartLibraryCitation`): a IA nunca escreve na biblioteca. Vazio é a peça com `Part.IsCutter` (lido pela sintaxe): "Furar a peça aberta" pede um clique numa face (`CadViewModel.BeginFacePick`), o primeiro `Point3D` e o primeiro `Vector3D` do vazio recebem o ponto e a direção já em coordenadas locais, e a linha entra no `Build()` pelo `PartSolidInserter`, sem `at:`. A IA do harness busca e importa sozinha (`search_library`, `import_library_part` em `AvaloniaCadEditor.Harness/Tools/`), pela biblioteca que chega em `CadScriptContext.Library`, sem o índice no prompt. A aba é a de índice 1: `CadViewModel.CodeTabIndex` passou a 2. Plano: `docs/planos/2026-11-11-biblioteca-de-pecas.md` |
| Mudar a cena virtual (a do app sem pasta: só na memória, sair dela, salvar em pasta) | `Application/Scenes/SceneProject.cs` (`InMemory`, `IsInMemory`), `Application/Scenes/SceneProjectTemplate.cs` (`PartFile`, `CreateFrom`), `SceneScriptViewModel` (`OpenInMemoryScene`, `HasInMemoryChanges`, `ConfirmDiscardInMemoryAsync`, `SaveSceneToFolderAsync`), porta `Application/Interfaces/IConfirmationService.cs` e `UI/Services/AvaloniaConfirmationService.cs` | não há mais modo de arquivo único: `_project` nunca é nulo, e quem precisa do disco pergunta `IsInMemory` (gravar, watcher, recarga, criar arquivo, última cena). `ToFullPath` lança na cena virtual, para pegar acesso a disco que escapou. Sair com mudanças (abrir/criar cena, carregar código, fechar a janela em `MainWindow.OnClosing`) pergunta antes. Plano: `docs/planos/2026-11-21-cena-virtual.md` |
| Criar um comando de UI que faz trabalho assíncrono | `UI/ViewModels/RelayCommand.cs` | use o construtor `RelayCommand(Func<Task>, onError, canExecute)`: um lambda `async` no construtor de `Action` vira `async void` e a exceção derruba o app. `AsyncCommandTests` reprova o lambda `async` sem tratador |
| Mudar a árvore ou o inspector | `UI/ViewModels/ModelTreeViewModel.cs`, `PropertyInspectorViewModel.cs` | o inspector escreve no **código**, não no objeto |
| Mudar o export para o SketchUp (COLLADA `.dae`) | `Application/Export/SceneExportCollector.cs` (o que vira componente, grupo ou pasta), `Infrastructure/Export/Collada/ColladaDocument.cs` (o XML), porta `Application/Interfaces/ISceneFileWriter.cs` | peça = componente por `(Definition.Id, cor)` dentro de uma pasta pelo tipo; sólido solto = grupo; instância **espelhada** sai como grupo com a malha do mundo. Números sempre em `InvariantCulture`. Outro formato = outro `ISceneFileWriter`, sem tocar no coletor |
| Mudar a exportação de objetos para STL sem a janela (`list`, `export`) | `Application/Export/SceneObjectExportService.cs` (avaliar, achar pelo nome, construir, gravar), `Application/Export/SceneObjectCatalog.cs` (o que é objeto, resolução de nomes), `Application/Export/MeshClosureCheck.cs`, `UI/Cli/ListCommand.cs`, `UI/Cli/ExportCommand.cs`, `UI/Cli/SceneObjectArgs.cs`; para a IA do chat, `Harness/Tools/Export/ExportStlTool.cs` (`export_stl`, pasta em `StlExportSetup`, ligada em `UI/App.axaml.cs`) | objeto = feature de topo que não é ferramenta. Peça sai no **referencial dela** (a malha da `Definition`; espelhada na montagem, espelhada em X para não trocar de mão), sólido solto no mundo; `--mundo` tudo como na montagem. `--fino` só endurece os settings do usuário (`SceneObjectExportService.Fine`). Um kernel por serviço e uma resolução só: o cache por definição do kernel não separa resoluções. Mesmos exit codes do `check`. A `export_stl` usa `ExportFeaturesAsync` sobre a cópia de trabalho, um kernel novo por chamada, e grava só na pasta da composição (`Documentos/AvaloniaCad/STL`, ou `StlExportFolder` no `harness_settings.json`): a IA escolhe os objetos, nunca o caminho. Plano: `docs/planos/2026-12-08-exportar-stl-pela-linha-de-comando.md` |
| Mudar o export para o SolidCraft (montagem: STEP por peça + script `montagem.json`) | `Application/Export/SolidCraftAssembly.cs` (o que vira componente e ocorrência, o script), `Application/Export/SolidCraftExportService.cs`, portas `IGeometryKernel.ExportStep` e `Application/Interfaces/ISolidCraftCli.cs`, `Infrastructure/Export/SolidCraft/SolidCraftCli.cs`, `UI/Cli/ExportSolidCraftCommand.cs`, `CadViewModel.ExportSolidCraftCommand` | componente pela regra do COLLADA (`Definition` + cor; espelhada e sólido solto no mundo, porque o SolidCraft recusa espelho). O STEP entra com `flatten: true` e as ocorrências são achadas pelo nome `Componente:N`, na ordem de criação: não mude a ordem dos comandos sem rodar `SolidCraftExportTests` com o `solidcraft-cli` instalado. O OCCT imprime no stdout ao gravar STEP: o `ExportStep` passa por `NativeStdout.Silenced`. Um kernel novo por exportação, também na janela. `.sc` existente não é sobrescrito sem `--sobrescrever`. Plano: `docs/planos/2026-12-21-exportar-montagem-solidcraft.md` |
| Mudar a validação headless | `UI/Cli/CheckCommand.cs`, `Application/Scenes/SceneCheckService.cs` | exit codes: 0 ok, 1 erro de cena, 2 uso/pasta inválida. O resumo traz a editabilidade; `--estilo` lista os avisos (CAD0201) e `--strict` faz o CAD0200 reprovar |
| Mexer nas configurações de tesselação | `Infrastructure/Settings/JsonTessellationSettingsProvider.cs`, `Domain/Settings/TessellationSettings.cs` | **leia §5.7 antes** — o cache validado por data não é desperdício |
| Mudar a composição / injeção | `UI/App.axaml.cs` | ciclo `CadViewModel` ↔ `SceneScriptViewModel`, ver §6.1 |

### 4.1 Tipos com nome parecido — não confunda

| Tipo | Camada | É |
|---|---|---|
| `IGeometryEngine` | Domain | geometria **2D** de sketch: interseção, snap, trim, extend, offset |
| `IGeometryKernel` | Application | geometria **3D** B-Rep: constrói sólidos e devolve malha |
| `MathGeometryEngine` | Infrastructure | implementação 2D real |
| `OpenCascadeGeometryKernel` | Infrastructure | implementação 3D real (a usada) |
| `PureMathGeometryKernel` | Infrastructure | kernel 3D alternativo sem OCCT |

---

## 5. Invariantes

### 5.1 Adicionar um tipo de feature toca 7 lugares

Esquecer qualquer um deles produz falha **silenciosa** (sólido não aparece, ou aparece com
geometria velha do cache):

1. `Domain/Features/XFeature.cs` — herda de `FeatureBase`.
2. `OpenCascadeGeometryKernel.BuildShape` — novo `else if` no dispatch.
3. `Domain/Features/FeatureFingerprint.Append` — novo `case` + `AppendX`. **Sem isso a feature
   nunca é cacheada entre execuções** (degrada desempenho, mas é seguro). `FeatureFingerprintTests`
   falha se uma propriedade pública geométrica ficar de fora.
4. `Application/Services/FeatureCodeGenerator` — se alguma ferramenta gera a feature.
5. `Application/Ai/CadScriptRules` + `Prompts/CurrentPromptProfile.Examples` — para a IA saber que existe.
6. `UI/ViewModels/ModelTreeViewModel` / `PropertyInspectorViewModel` — se precisa aparecer ou ser editável.
7. `Analysis/FactExtractor` — um `case` no `Walk` e o tipo em `HandledFeatureTypes`, **ou** o motivo em
   `IgnoredFeatureTypes`. Sem isso a feature some das cotas e das guias de referência sem erro;
   `FactExtractorCoverageTests` falha até a decisão ser tomada.

### 5.2 Sólidos são rastreáveis por nome

Cada sólido em uma cena precisa de **uma declaração própria**, com `Name` literal igual ao nome
da variável, único no arquivo. Nunca em laço, LINQ ou com nome interpolado. É o que liga sólido
↔ linha de código ↔ seleção ↔ árvore. Texto normativo completo em
[`CadScriptRules.TrackableSolids`](AvaloniaCadEditor.Application/Ai/CadScriptRules.cs).
Vale para o `FeatureCodeGenerator` e para qualquer código que escreva cena.

A regra é conferida pelo `CadScriptEditabilityLint`: resposta da IA que a quebra volta para correção, e o
`check` a reporta como CAD0200. A cena `AiCore` ainda tem cinco peças antigas fora dela, travadas como linha de
base por `CadScriptEditabilityLintTests` (nenhuma peça nova pode entrar na lista).

### 5.3 Geometria que falha devolve malha vazia, não exceção

O kernel **nunca** propaga exceção de construção. Registra o motivo em `BuildProblems`
(indexado por `IFeature.Id`, com o nome da feature já embutido na mensagem) e devolve
`TriangleMesh.Empty`. `CadViewModel.ReportBuildProblems` leva isso à barra de status.

A razão de `BuildProblems` viver junto do cache de formas, e não da última chamada: o cache de
malhas **guarda a malha vazia** e não chamaria o kernel de novo, então a explicação precisa
sobreviver à chamada.

### 5.4 `Part` é `record` — a igualdade por valor é a chave do cache

`Part` deve ser declarada como `record` com construtor primário. A igualdade por valor gerada
pelo compilador é usada como chave de cache (`SceneBuilder.GetOrBuildDefinition`): peças com os
mesmos parâmetros constroem geometria **uma vez** e cada `PartInstance` só acrescenta um
`Placement`. Trocar para `class` silenciosamente mata esse cache.

`Build()` deve ser **puro**: coordenadas locais, sem `AddFeature`, sem I/O.

Uma peça pode ser **operando** dentro do `Build()` de outra: `new FuroPorca(...).Instance("nome")`
(`PartExtensions.Instance`, em `Part.cs`). A definição vem do mesmo `GetOrBuildDefinition`,
portanto sub-peças iguais compartilham geometria. A instância não entra na cena. Para quem percorre a
árvore, ela é uma `PartInstance` dentro da `Definition` da hospedeira: o `FactExtractor`
qualifica os nomes como `instancia/solido`, a revelação de ferramentas a mostra como uma
ferramenta só, e o `RoslynPartSolidTracer` a trata como sólido-folha da hospedeira.

### 5.5 Rotação e `FilletFeature`

O wrapper OCCT só sabe transladar sólidos. Instância **só com translação** reaproveita o sólido
da definição e translada uma cópia; **com rotação**, o sólido é reconstruído do zero já em
coordenadas do mundo. `FilletFeature` girado é **proibido** (`NotSupportedException`): a receita
depende das arestas do sólido base, que não existem naquela orientação.

### 5.6 O `SceneBuilder` é por execução

`SceneHost` usa `AsyncLocal`. Cena e validação da IA podem rodar ao mesmo tempo sem se misturar.
Não introduza estado estático mutável em `Scene` / `SceneHost`.

### 5.7 O cache de settings é validado por data de modificação — não o simplifique

`JsonTessellationSettingsProvider` guarda o último conteúdo lido, mas **consulta
`File.GetLastWriteTimeUtc` em toda chamada**. Parece desperdício e não é: seis dos oito campos de
`TessellationSettings` (as duas deflexões, `FaceSegments`, `CreaseAngle` e as duas cores de
aresta) **não têm controle na interface** — editar o JSON à mão é a única forma de ajustá-los.

Trocar isso por um cache cego quebra duas coisas, e a segunda é pior:

1. a edição manual deixa de aparecer sem reiniciar o app;
2. os setters da UI (`CadViewModel.ShowInternalEdges`, `ProfileSegments`) fazem *ler os oito
   campos → mudar um → gravar os oito*. Com cache cego, esse ciclo regrava os valores velhos por
   cima e **apaga o ajuste manual em silêncio** — um clique num checkbox destrói uma calibração
   de `LinearDeflection`.

`GetSettings` também devolve sempre uma **cópia**: `TessellationSettings` é mutável, quem chama
altera o objeto antes de salvar, e a instância cacheada não pode enxergar essa alteração (a chave
do cache de malhas do kernel, `GeometryKey`, é montada desses campos). Pela mesma razão o
snapshot é trocado por inteiro e nunca mutado no lugar: a render thread lê sem lock.

Dois testes em `Tests/Settings/JsonTessellationSettingsProviderTests.cs` travam exatamente isso
(`GetSettings_QuandoOUsuarioEditaOArquivoAMao_PassaAVerOValorNovo` e
`LerMutarGravar_DepoisDeEdicaoManual_NaoApagaOCampoEditado`): ambos passam com o código atual e
falham com um cache cego.

---

## 6. Dívida técnica conhecida

Itens verificados, com local. Não são bugs abertos pedindo correção — são o que você vai
encontrar e deve entender antes de "consertar".

### 6.1 Composição manual com ciclo e `null!`

[`App.axaml.cs:48`](AvaloniaCadEditor.UI/App.axaml.cs#L48) passa `null!` para `scriptEditor` e na
linha 52 faz `viewModel.ScriptEditor = scriptEditor`: `CadViewModel` ↔ `SceneScriptViewModel` é
circular, resolvido por property setter. `_filePickerService!` e `_reconstructionService!` também
são null-forgiving — NRE em runtime para quem construir o VM de outro jeito (e os testes constroem).
Não há container de DI.

### 6.2 Defaults de construtor furam a camada

[`CadViewModel.cs:1148-1149`](AvaloniaCadEditor.UI/ViewModels/CadViewModel.cs#L1148):
`settingsProvider ?? new JsonTessellationSettingsProvider()` e `stlService ?? new StlService()`.
O acoplamento UI→Infrastructure fica escondido num valor default, por conveniência de teste —
o oposto do que a `IGeometryKernel` conquistou.

### 6.3 Dois god objects

`CadViewModel` (2371 linhas) acumula hover/pick com timer, ciclo TAB entre candidatos, estado de
ferramenta, isolamento de seleção, a entidade aberta com duplo clique (`EditContext`, nível de
seleção, para onde as ferramentas gravam), work plane, export STL e dispatch de teclado.
`SceneScriptViewModel` (2037) acumula projeto em disco, watcher, abas, undo/redo (inclusive o de
vários arquivos), navegação F12/F2, parâmetros de peça, a gravação na peça aberta e o run. Os dois
crescem a cada feature: as regras novas já nascem fora deles (`Application/EditContext/`), mas a coordenação continua entrando aqui. Extrações candidatas:
`HoverPickController`, `SceneProjectSession` e um controlador da entidade aberta.

### 6.4 Restos da arquitetura antiga

- A pasta `AiCore.Avalonia` está vazia e fora do git (sobra local, sem projeto).
- `PlanarTopologyService` é a única implementação de serviço que vive em `Domain/Services/`
  (as outras estão em `Infrastructure`).

### 6.5 Nullable declarado mas nem sempre honrado

`<Nullable>enable</Nullable>` em todos os projetos. No `OpenCascadeGeometryKernel.cs` os construtores
de sólido já declaram `OcctShape?` (**`BuildShape` pode devolver `null`**, teste antes de usar), mas
`OcctFilletBuilder.cs` e `OcctProfileGeometry.cs` ainda declaram não-anulável e retornam `null`.
Build atual (sem incremental): 22 avisos, sendo 11 CS0067 (evento `CodeGenerated` nunca disparado,
ver §3.2), 5 CS8603 e o resto em testes.

---

## 7. `AiCore` é biblioteca **e** cena ao mesmo tempo

A pasta `AiCore/` acumula dois papéis:

- **Biblioteca** compilada no build: `Abstractions/`, `Models/`, `Services/`.
- **Cena de teste real** (uma impressora 3D com 14 peças): `Cena.cs`, `Pecas/**`, `.cad/`.

Os fontes da cena saem do build por `<Compile Remove>` e voltam como `<None>`
([`AiCore.csproj`](AiCore/AiCore.csproj)) — são compilados **só pelo `RoslynSceneEvaluator` em
runtime**. Consequência: **um erro de sintaxe em `AiCore/Pecas/` passa o build inteiro.** O
`check --geometry` cobre isso, mas hoje depende de execução manual.

---

## 8. Validar uma mudança

```bash
# Build (ver armadilha abaixo)
dotnet build AvaloniaCadEditor.slnx

# Testes do app e do harness
dotnet test AvaloniaCadEditor.Tests/AvaloniaCadEditor.Tests.csproj
dotnet test AvaloniaCadEditor.Harness.Tests/AvaloniaCadEditor.Harness.Tests.csproj

# Validar uma cena sem abrir a janela: 0 = ok, 1 = erro de cena, 2 = uso/pasta inválida
AvaloniaCadEditor.UI.exe check AiCore --geometry

# Listar os objetos de uma cena e exportar alguns para STL (peça no referencial dela), sem a janela
AvaloniaCadEditor.UI.exe list Teste2 --medir
AvaloniaCadEditor.UI.exe export Teste2 --nome endstop --nome adaptador_endstop -o stl --fino
```

**Armadilha de build:** com o app aberto, o build falha com `MSB3021`/`MSB3027` ("O arquivo é
bloqueado por: AvaloniaCadEditor.UI") na cópia dos DLLs para `AvaloniaCadEditor.UI/bin/`. **Isso
não é erro de código** — feche o app (e o Visual Studio, que também segura os DLLs) e rode de
novo. Para só checar compilação sem o lock, builde um projeto de biblioteca:
`dotnet build AvaloniaCadEditor.Infrastructure/AvaloniaCadEditor.Infrastructure.csproj`.

**Para compilar e testar tudo sem fechar o app**, redirecione só o `bin` (o `obj` pode continuar
no lugar, o app não o abre):

```bash
dotnet test AvaloniaCadEditor.Tests/AvaloniaCadEditor.Tests.csproj -p:BaseOutputPath=/caminho/alternativo/
```

Com isso, três testes de `CheckCommandProcessTests` falham com *"Expected dir not to be null
because os testes rodam dentro da pasta da solução"*: eles procuram o `AvaloniaCadEditor.UI.exe`
subindo a partir de `AppContext.BaseDirectory`, que agora está fora da solução. **São falhas do
atalho, não do código** — as outras valem.

### Onde os testes moram

| Pasta | Cobre |
|---|---|
| `Tests/BehaviorTests/` | ferramentas e kernel ponta a ponta (volume/área da malha, não contagem de triângulos) |
| `Tests/Features/` | fingerprint, fillet, detector de arestas, cache de malha |
| `Tests/Scenes/` | projeto de cena, edição de peça, tracer, navegação, `check` |
| `Tests/Ai/` | protocolo, validador, sessão de chat, contexto e escopo, cliente LLM, perfis de endpoint |
| `Tests/Analysis/`, `Tests/Drafting/` | fatos, relações e cotas, inclusive sobre peças reais de `AiCore/Pecas` |
| `Harness.Tests/` | laço de agente (com modelo roteirizado), Inspetor, papéis, inspeção da cena, HLR e vista em texto |

Estes testes funcionam como travas de arquitetura e devem continuar passando:

- `FeatureFingerprintTests` — falha se uma propriedade geométrica pública ficar fora do fingerprint.
- `CadScriptProtocolExamplesTests` — compila e executa **cada** exemplo few-shot de **cada** perfil de
  pré-prompt: o dialeto ensinado à IA não pode apodrecer.
- `CadScriptPromptProfilesTests` — o perfil `atual` bate com o golden; todo perfil traz o formato de resposta.
- `CadScriptRulesTests` — garante que prompt, `.cad/api.md` e `AGENTS.md` usem o mesmo texto.
- `CadScriptEditabilityLintTests` — nenhum exemplo few-shot quebra a regra dos sólidos rastreáveis, os do perfil
  `editavel` não têm nenhum aviso, e a `AiCore` não ganha peças novas fora da regra.
- `ArchitectureTests` (Harness.Tests) — nenhum projeto do app referencia o Harness; o Harness não referencia
  Infrastructure nem UI; AiCore não referencia nada; Application não referencia Drafting.
- `ArchitectureDocTests` — todo caminho citado em backticks neste arquivo existe, e todo projeto da `.slnx`
  aparece na tabela da §2. Mapa velho falha o teste em vez de mandar alguém para um arquivo que não existe.

---

## 9. Funcionalidades congeladas

Código que funciona e fica no app, mas está **parado**: ninguém o estende agora e ele não deve ser lido
ao trabalhar em outra coisa. Cada uma diz por que parou, de que arquivos é feita e onde ela encosta no
resto. O plano dela é o ponto de retomada.

**A regra.** Ao trabalhar em outra coisa, não abra estes arquivos nem os cite como exemplo. Se uma mudança
num tipo compartilhado quebrar a compilação deles, ajuste o mínimo para compilar, sem refatorar. Se um
teste deles quebrar por isso e o conserto não for imediato, marque com `[Fact(Skip = "...")]`, diga o
motivo e anote no plano. Mudar a funcionalidade em si só a pedido.

### 9.1 Cotas que editam o código (selecionar uma cota, ver os números que a mudam, aplicar um valor)

**Por que parou:** a tela é boa, mas quem muda a dimensão não controla o que se move junto: a resposta vem de
sondar os literais do código, e o código gerado pelos modelos ainda pode mudar de forma. Retomar quando
houver um jeito de dizer o que a dimensão deve arrastar.
Plano, mapa técnico e limites vistos no uso: `docs/planos/2026-11-10-cota-alavancas.md`.

Arquivos só dela:

- `AvaloniaCadEditor.Application/Levers/` (`CodeLever`, `LeverStudy`, `LeverOptionFinder`, `LeverVertexRuns`, `LeverSolver`, `LeverSourceEditor`)
- `AvaloniaCadEditor.Application/Interfaces/ILeverProbe.cs`
- `AvaloniaCadEditor.Infrastructure/Scripting/RoslynLeverInstrumenter.cs`, `AvaloniaCadEditor.Infrastructure/Scripting/RoslynLeverProbeFactory.cs`
- `AvaloniaCadEditor.Analysis/FactMotion.cs`, `AvaloniaCadEditor.Drafting/DimensionGauge.cs`
- `AvaloniaCadEditor.UI/Drafting/DimensionLeversViewModel.cs`, `AvaloniaCadEditor.UI/Drafting/LeverOptionItem.cs`
- Testes: `AvaloniaCadEditor.Tests/Drafting/DimensionLeverTests.cs`, `AvaloniaCadEditor.Tests/Drafting/LeverMeasureTests.cs`, `AvaloniaCadEditor.Tests/Drafting/DimensionLeversViewModelTests.cs`

Onde encosta no resto (o que remover se um dia sair, e o que ajustar se quebrar):

| Arquivo | O que tem dela |
|---|---|
| `UI/App.axaml.cs` | passa `RoslynLeverProbeFactory` ao `DraftingViewModel` |
| `UI/Drafting/DraftingViewModel.cs` | a propriedade `Levers`, `Levers.Update` e `Levers.Toggle` no clique da cota |
| `UI/Drafting/DraftingRenderPass.cs` | cor da cota selecionada, contornos do que ela mede e do que a opção move, fantasma da prévia (`AddOutlines`) |
| `UI/Drafting/DraftingLabelsOverlay.cs` | cor do texto da cota selecionada e a dica do clique |
| `UI/Drafting/DraftingLegend.axaml` | o painel de opções, valor novo e Aplicar |
| `UI/Views/MainWindow.axaml.cs` | Esc tira a seleção da cota |
| `UI/ViewModels/SceneScriptViewModel.cs` | `RevealLocation` e `ApplySourceEditAsync` (genéricos; `ApplySourceEditAsync` também serve ao "Atualizar da biblioteca", então fica se ela sair) |
| `Analysis/Facts.cs` | `AnalysisSubject.For`, que o desenho também usa: fica mesmo sem ela |

Se a funcionalidade sair do app, guarde-a antes numa tag (`arquivo/cota-alavancas`) e tire os arquivos e os
pontos de contato acima.
