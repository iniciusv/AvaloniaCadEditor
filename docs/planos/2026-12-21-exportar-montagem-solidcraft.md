# Exportar a cena como montagem para o SolidCraft

**Status:** Implementado (v1) · **Data:** 2026-12-21 · **Branch:** `feat/linux`

## Objetivo

Abrir a cena no SolidCraft (CAD paramétrico) **como montagem**: cada tipo de peça é um componente com
geometria exata (B-rep, não malha) e cada instância do código é uma ocorrência desse componente, no lugar
em que está na cena. A cena de teste é a `Teste2` (perfis 2020, blocos, braços e endstops).

```bash
AvaloniaCadEditor.UI export-solidcraft Teste2 -o ~/Teste2-solidcraft
```

Na janela: aba de arquivos, *Export SolidCraft (assembly)*, escolher a pasta.

## O que sai

```
<saida>/
  pecas/<Componente>.step   um STEP exato por componente (a peça no referencial dela)
  montagem.json             script de comandos do SolidCraft que monta tudo
  ocorrencias.tsv           ocorrência do SolidCraft (Tipo:N) → nome do objeto na cena
  <Cena>.sc                 o projeto montado, se o solidcraft-cli estiver instalado
```

Sem o `solidcraft-cli`, o relatório dá o comando para montar à mão:
`solidcraft-cli run montagem.json --script-relative --save Cena.sc`.

## Decisões

- **Um STEP por peça + script, não um STEP de montagem.** O `OcctNet.Wrapper` 0.1.1 só expõe
  `ExportStep` de uma forma; montagem com nomes (XCAF) exigiria código nativo. O script usa os comandos do
  próprio SolidCraft e dá o mesmo resultado nele.
- **Mesma regra de componente do COLLADA** (`SceneExportCollector`): mesma `Definition` e mesma cor = um
  componente. Instância **espelhada** e **sólido solto** viram componente próprio, já no mundo: o
  SolidCraft recusa matriz com espelho.
- **`file.insert_step` com `flatten: true`.** Peça que é um composto (o `EndstopMecanico` tem dois sólidos)
  viraria um produto por sólido, em subcomponentes com o mesmo nome do componente, e aí nem o componente nem
  as ocorrências se acham pelo nome. Achatada, é um componente com um corpo por sólido.
- **Ocorrências pelo nome `Componente:N`.** O SolidCraft numera as ocorrências na ordem em que são
  criadas e não deixa renomeá-las; o script cria na ordem da cena e move cada uma com `occurrence.move`
  `to_matrix` (absoluta, `space: world`). O nome do código fica na `ocorrencias.tsv`.
- **Matriz sem arredondar.** Só zera o ruído (|v| < 1e-12): arredondar a rotação a tiraria da tolerância
  de rigidez do SolidCraft (|RᵀR − I| ≤ 1e-9).
- **Um `.sc` que já existe é mantido** (`--sobrescrever` refaz). Ele pode ter juntas feitas no SolidCraft;
  o STEP é inserido com vínculo (`link` padrão), então a geometria nova chega por *Atualizar vínculos*.
- **O OCCT escreve no stdout** as estatísticas da tradução STEP. `NativeStdout.Silenced` troca o descritor
  1 por `/dev/null` durante o `ExportStep` (Linux e macOS), para a `--json` continuar sendo JSON.
- **Kernel próprio por exportação**, também na janela: o STEP é gravado em segundo plano e o kernel da UI
  não é thread-safe.

## O que não vai

- O **histórico paramétrico**: os parâmetros (`Medidas.cs`) e as features do código chegam como sólidos
  importados. Traduzir CadScript em features do SolidCraft seria um compilador.
- **Submontagens**: as peças da cena estão todas na raiz e uma peça não contém outras, então a montagem tem
  um nível. Agrupar exigiria um conceito de grupo no CadScript.
- **Juntas e restrições**: a cena só tem posições.
- Instância espelhada com chanfro ou fillet não sai (o kernel não reconstrói fillet espelhado) e aparece
  como erro no relatório.

## Verificação

- `SolidCraftExportTests`: plano (componentes, ocorrências, espelhada, escondida), script (comandos,
  matrizes), `.sc` mantido, falha do SolidCraft, erro na cena e, com o `solidcraft-cli` instalado, a caixa
  de cada peça medida no SolidCraft contra a cena.
- `Teste2`: 11 peças em 7 componentes; a caixa de cada ocorrência no SolidCraft bate com a do export STL
  `--mundo` com desvio de até 4e-6 mm.

## Código

- `Application/Export/SolidCraftAssembly.cs`: `SolidCraftAssemblyPlanner` (o plano) e `SolidCraftScript`
  (o `montagem.json` e a `ocorrencias.tsv`).
- `Application/Export/SolidCraftExportService.cs`: avalia, grava os STEPs, o script e chama o CLI.
- Portas: `IGeometryKernel.ExportStep`, `Application/Interfaces/ISolidCraftCli.cs`.
- `Infrastructure/Export/SolidCraft/SolidCraftCli.cs` (acha o executável: `SOLIDCRAFT_CLI`, PATH,
  `~/.local/bin`), `Infrastructure/OpenCascade/NativeStdout.cs`.
- `UI/Cli/ExportSolidCraftCommand.cs`, `CadViewModel.ExportSolidCraftCommand`.
