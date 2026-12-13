# AvaloniaCadEditor.Harness

Este módulo reúne o harness de ferramentas da IA: o contrato e o registro de ferramentas, o laço
de agente, os papéis (Editor e Inspetor), a vista em texto (HLR em CPU), as cotas e o protocolo de
ferramenta em texto.

O plano completo está em [docs/planos/2026-10-16-ia-ferramentas-tool-calling.md](../docs/planos/2026-10-16-ia-ferramentas-tool-calling.md).

## Regras de dependência

```
UI (composition root) ─┐
PromptEval ────────────┼──► Harness ──► Application, Drafting, Analysis, Domain, AiCore
Harness.Tests ─────────┘
Application ──X──► Harness / Drafting
Domain, Drafting, Analysis, AiCore, Infrastructure ──X──► Harness
```

- **Só o Harness conhece o Harness.** Nenhum projeto do app o referencia; quem o liga é o
  composition root (UI) ou o PromptEval.
- **O Harness não referencia Infrastructure nem UI.** O kernel (`IGeometryKernel`) e o avaliador
  (`ISceneEvaluator`) chegam pelas portas do Application.
- Essas regras são verificadas por [ArchitectureTests](../AvaloniaCadEditor.Harness.Tests/Architecture/ArchitectureTests.cs).

## Regra de promoção (YAGNI)

Um algoritmo nasce aqui, mesmo que seja genérico (o HLR, por exemplo). Ele só sobe para
Domain ou Drafting quando o app ganhar um **segundo consumidor**, como uma folha 2D com linhas
ocultas.

Nos projetos do app só entram dois tipos de mudança, e cada uma vai em um commit separado:
- mudanças com valor próprio para o app, como os perfis de endpoint, que permitem usar um modelo
  local no chat de hoje;
- extrações sem mudança de comportamento, como uma interface nova ou uma classe que passa de
  `internal` a `public`.

## Organização

| Pasta | Conteúdo |
|---|---|
| `Agents/` | Laço de agente (`tool_calls` → executa → reenvia) e limites de passos e tempo |
| `Roles/` | Papéis, configuração própria (`harness_settings.json`) e resolução de papel → `LlmOptions` |
| `Tools/` | `ICadTool`, o contexto do turno (cópia de trabalho + `Revision`), o registro e as ferramentas em `Query/`, `Edit/`, `Verify/` e `Export/` (`export_stl`: grava STL em disco, fora da cópia de trabalho; só existe quando a composição passa um `StlExportSetup`) |
| `Inspection/` | Avaliação da cópia de trabalho com cache, resolução de alvo, malha e referencial |
| `Views/` | Base de projeção (vistas padrão e Iso), HLR em CPU e texto da vista |
| `Protocol/` | Fallback ```` ```tool ```` para servidores sem tool calling e a detecção do suporte |
| `Skills/` | Skills: modos de trabalho do Editor que se ligam e desligam (`questionar`, `revisar`, `parametrico`) |

## Skills

Uma skill é um pacote de instruções que muda como o Editor conduz o turno, sem ferramenta e sem
código. As que vêm com o app estão em `SkillRegistry.Default()`:

| Id | O que faz |
|---|---|
| `questionar` | Confere o pedido contra a geometria antes de editar. Se faltar uma decisão que a cena não responde, não altera nada e responde só com as perguntas, cada uma com uma sugestão. |
| `revisar` | Depois de editar, compara as caixas e os eixos das peças novas ou movidas com o pedido e mostra uma seção **Conferência** na resposta. |
| `parametrico` | Libera parâmetros, variáveis, laços e funções para calcular valores (mantendo os sólidos rastreáveis). Com o perfil de prompt `editavel`, desliga a rodada de correção de estilo do turno. |

Há duas formas de usar uma skill:
- **Ligada** no painel do chat (`harness_settings.json`, campo `Skills`): as instruções vão no system
  prompt e valem para a conversa toda.
- **Num pedido só:** comece a mensagem com `/id`, por exemplo `/questionar põe um motor no eixo Z`. O
  comando sai do texto, e as instruções vão junto com aquele pedido.

O rastro do turno (seção "Ferramentas" do balão) mostra as skills que valeram. Para comparar com e sem
skill, use o PromptEval: `skills` no `case.json` ou `--skills`.

## Boas práticas

- **Ferramentas finas.** Validam os argumentos, delegam a um serviço e formatam o resultado. Não
  há geometria dentro de uma `ICadTool`.
- **Algoritmos puros.** As classes de `Views/` não têm I/O nem estado e são testadas isoladamente.
- **Estado.** Fica no serviço ou no contexto do turno, nunca em campo estático.
- **Texto para a LLM.** Números em `CultureInfo.InvariantCulture` com no máximo 3 casas decimais
  (formato `0.###`) e saída determinística.

## Modelos locais

Os detalhes de cada servidor (chave, tools, campo de raciocínio, contexto) estão em
[docs/referencias/servidores-locais-openai.md](../docs/referencias/servidores-locais-openai.md).

No **Ollama**, o contexto padrão é baixo e não dá para mudá-lo pela API OpenAI. Crie um modelo com
`PARAMETER num_ctx <n>` num Modelfile; sem isso, o histórico é truncado sem nenhum aviso.
