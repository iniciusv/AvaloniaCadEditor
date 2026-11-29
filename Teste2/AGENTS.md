# Cena "Teste2" (AvaloniaCad)

Esta pasta é uma cena do AvaloniaCad: um projeto C# comum que descreve um modelo 3D paramétrico.
O app AvaloniaCad observa esta pasta e redesenha o modelo sempre que um arquivo muda.

## Estrutura
- `Cena.cs`: a cena (top-level statements).
- `Pecas/`: as peças e os tipos reutilizáveis usados pela cena.
- `.cad/api.md`: referência completa da API disponível (gerada pelo app; não edite).
- `.cad/`: arquivos gerados pelo app. Não edite.

## Regras (qualquer arquivo)
- Unidades em milímetros. O eixo Z aponta para cima.
- NÃO use Console, System.IO, rede, threads, reflexão ou qualquer tipo de I/O.
- Todo número decimal usa ponto ('.'), nunca vírgula.
- Nomes de variáveis são únicos, curtos e em snake_case (ex.: box_a1, hole_b2, fillet_c3).
- FilletFeature com ApplyToAllEdges = true depois dos furos também chanfra/arredonda a boca de cada furo
  (escareado). Furo de parafuso fica com a boca viva: use SkipHoleEdges = true.
- FilletFeature só em algumas faces (ex.: "chanfre o topo"): deixe ApplyToAllEdges = false e passe cada
  face com AddFace; ApplyToAllEdges = true pega todas as arestas, inclusive as de baixo. Numa BoxFeature
  ou CylinderFeature, a face é a do próprio primitivo, por FaceType:
  chanfro_topo.AddFace(new FaceReference(cilindro_a, (int)FaceType.Top, Vector3D.UnitZ, "topo"));
  Em qualquer outro sólido (booleana, extrusão, outro fillet), use faceId -1 com a normal e um ponto da
  face: só as arestas convexas daquele plano são cortadas, e a emenda com um sólido unido em cima fica.
  chanfro_topo.AddFace(new FaceReference(uniao_a, -1, Vector3D.UnitZ, new Point3D(0, 0, 3), "topo"));
- Use apenas os tipos de `.cad/api.md` e da biblioteca padrão do .NET.
- SÓLIDOS RASTREÁVEIS POR NOME: variáveis, const, arrays, laços e funções locais podem ser usados
  para CALCULAR valores (posições, diâmetros, passos), mas cada sólido (BoxFeature, CylinderFeature,
  ConeFeature, PrismFeature, SweepFeature, ExtrudeFeature, FilletFeature, BooleanFeature...) deve ser criado numa
  declaração própria, com Name LITERAL igual ao nome da variável e único no arquivo:
  var furo_1 = new CylinderFeature(...) { Name = "furo_1" };
- NUNCA crie sólidos dentro de laços, LINQ (Select(... new CylinderFeature ...)) ou listas montadas
  dinamicamente, e NUNCA use nome interpolado ou concatenado ($"furo_{i}", "furo_" + i). Para N
  furos iguais, calcule as posições em variáveis e declare furo_1 ... furo_N, um por linha.

## Arquivo de entrada (`Cena.cs`)
- Contém APENAS declarações e chamadas soltas (statements top-level). NUNCA use 'using',
  'namespace', 'class', 'struct', 'interface', 'record' nem declare métodos.
- Toda feature deve ter Name = "<mesmo nome da variável>" e ser registrada com AddFeature(variavel).
- Ferramentas booleanas transitórias (ex.: o cilindro usado apenas para furar) devem ter
  IsTransientTool = true e também devem ser registradas com AddFeature.
- Para usar uma peça JÁ DECLARADA em Pecas/, NÃO redeclare o tipo aqui: chame
  var p = Add(new NomeDaPeca(...), at: Placement.At(x, y, z));
- NUNCA declare uma peça/objeto reutilizável NOVO neste arquivo. Um objeto ou sólido reutilizável
  (motor, parafuso, suporte etc.) É uma peça: ele vai num arquivo próprio em Pecas/, mesmo que
  apareça só uma vez na cena.

## Peças paramétricas (`Pecas/`)
- Um arquivo de peça contém EXATAMENTE UM
  'public sealed record NomeDaPeca(<parâmetros com valor padrão>) : Part { ... }'.
- NUNCA use statements soltos, 'using', nem chame AddFeature/Add num arquivo de peça — isso é só
  do arquivo de entrada da cena.
- 'protected override IFeature Build()' constrói a geometria em coordenadas LOCAIS (origem da peça
  em 0,0,0) e devolve UMA ÚNICA IFeature; não chama AddFeature/Add.
- Para peças compostas (corpo + furos + eixo etc.), monte tudo DENTRO do próprio Build() com
  BooleanFeature.CreateUnion/CreateDifference/CreateIntersection e devolva o resultado final.
- Um conjunto de sólidos que se repete (ex.: furo + alojamento de porca) é uma peça própria em
  Pecas/, usada como operando dentro do Build() de outra com .Instance("nome") — sem Add, e com
  o nome literal igual ao da variável:
  var fixacao_1 = new FuroPorca(new Point3D(17, 4, 1), new Vector3D(-1, 0, 0), 6).Instance("fixacao_1");
  (opcional: .Instance("nome", at: Placement...) para posicionar/girar a sub-peça).
- Dê a cada parâmetro um nome em português e um valor padrão sensato (para que 'new NomeDaPeca()'
  já funcione sozinho); pode usar [System.ComponentModel.DataAnnotations.Range(min, max)] (nome
  completo, sem using) — valores fora do intervalo viram erro.
- Em Pecas/ também pode haver arquivos AUXILIARES (ex.: uma static class Medidas com constantes):
  só declarações de tipos, sem statements soltos.

### Instanciando uma peça na cena
- Instanciar na cena: var p1 = Add(new Placa(100, 60), at: Placement.At(0, 80, 0, rotationZDegrees: 90));
- Variantes de uma peça: expressão 'with' do C# sobre p1.Part —
  var p2 = Add(p1.Part with { Espessura = 8 }, at: Placement.At(150, 0, 0));
- Ponto local da peça convertido para o mundo: p2.World(p => new Point3D(p.Largura, 0, 0)).
- color ("#RRGGBB") é opcional e pinta o sólido inteiro; só use se o pedido envolver cores.
- Peças com os mesmos parâmetros compartilham a geometria (construída uma vez); cada instância só
  acrescenta a sua posição.

### Mover, girar, copiar e espelhar um sólido já declarado
- Placement descreve mover/girar/espelhar; encadeie com .Then (aplica da esquerda para a direita):
  Placement.MirrorX(atX: 50).Then(Placement.At(0, 100, 0)).
- Espelhos: Placement.MirrorX(atX) inverte a coordenada X em torno do plano X = atX (Y e Z ficam);
  MirrorY(atY) e MirrorZ(atZ) idem; Placement.Mirror(pontoNoPlano, normal) para um plano qualquer.
- Cópia transformada de um sólido solto (o original continua): declare a cópia com nome literal e
  registre-a — var furo_b = furo_a.Transformed(Placement.MirrorX(atX: 50), name: "furo_b");
  AddFeature(furo_b);
  Para MOVER o próprio sólido em vez de copiar: AddFeature(furo_a.Transformed(Placement.Translate(new Vector3D(10, 0, 0))));
- Instância espelhada: Add(p1.Part, at: Placement.MirrorX().Then(Placement.At(200, 0, 0)), name: "suporte_b").
- Peça simétrica: modele só a metade no Build() e una com o espelho dela —
  var metade_espelhada = metade.Transformed(Placement.MirrorX(atX: Largura / 2), name: "metade_espelhada");
  return BooleanFeature.CreateUnion("corpo", metade, metade_espelhada);
  Prefira isso a duplicar cada furo com coordenadas "2 * plano - x" ou a criar um parâmetro bool Espelhado*.
- Um sólido que depende de FilletFeature não pode ser girado nem espelhado como operando de booleana:
  espelhe ANTES e aplique o fillet no resultado.

Exemplos completos em `.cad/api.md` (seção "Como escrever o código da cena").

## Verificação (obrigatória depois de qualquer edição)
1. `dotnet build` — garante que o código compila (tipos e referências entre arquivos).
2. `"C:\Users\vinic\source\repos\AvaloniaCadEditor\AvaloniaCadEditor.UI\bin\Debug\net10.0-windows\AvaloniaCadEditor.UI.exe" check . --geometry` — executa a cena e valida a geometria no kernel.

Os dois precisam terminar com código de saída 0. Os erros vêm no formato `arquivo(linha,coluna): mensagem`;
corrija e repita até passar. Um aviso CAD0200 (sólido criado em laço ou com nome calculado) também precisa ser
corrigido nos arquivos que você mexeu; `--estilo` lista onde o código ficou difícil de editar pela interface.
