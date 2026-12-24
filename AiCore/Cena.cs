var trilhoYPeca = new TrilhoMgn15(Comprimento: 350);
var carrinhoYPeca = new CarrinhoMgn15H();
var trilhoXPeca = new TrilhoMgn9(Comprimento: 250);
var carrinhoXPeca = new CarrinhoMgn9C();
// Hotend com bloco Volcano: 80 mm do bico ao topo do colar (o Volcano é mais alto que o bloco do V6). O colar
// continua o do V6 (Ø16 × 10), que o suporte aloja; o bloco (20) e o bico (6) são os do Volcano e o
// dissipador fecha os 80 mm.
var hotendPeca = new HotendV6(AlturaBico: 6, AlturaBloco: 20, AlturaHeatsink: 39.2);
var blocoFixacaoPeca = new BlocoFixacaoMgn9(Altura: 10);
var motorNema17Peca = new MotorNema17();
var suporteMotorNema17Peca = new SuporteMotorNema17(Espessura: 10);
var blocoConexaoMotorPeca = new BlocoConexaoMotor2020();
var placaSuporteCarrinhoYPeca = new PlacaSuporteCarrinhoY();
// --- Referência de altura: z = 0 é o chão (face de baixo da base, onde a impressora apoia) ---
// A cena é montada a partir do gantry (base dos trilhos Y) e a estrutura fixa pende dele: o carrinho Z
// fica onde o suporte_u_carrinho_z apoia no topo do tubo travessa, o trilho Z é centrado no carrinho, os perfis
// verticais são centrados no trilho e o perfil deitado da base fica uma altura de perfil abaixo dele.
// zBaseTrilhosY soma essa cadeia (com o carrinho Z no meio do curso), para a base cair em z = 0. Se a
// cadeia do eixo Z mudar de forma (lá embaixo), esta soma precisa acompanhar, ou o chão sai do zero.
// posicaoGantryZ é a altura do gantry medida do meio do curso (negativo = para baixo): move tudo o que
// os carrinhos Z levam e deixa parada a estrutura fixa (trilhos e perfis Z, base, motor, acoplamento,
// fuso e mesa), que é ancorada no meio do curso. O curso do trilho é ±119,3; −109,3 põe o bico no topo
// da mesa (z = 60) com o adaptador de Desnivel 20 e o hotend Volcano de 80 mm, 10 mm antes do fim do
// trilho. Se a altura do hotend mudar, este valor (e posicaoGantryZBicoNaMesa) muda junto, na mesma medida.
var extrusaoSobTrilhoYPeca = new Extrusao2020(Comprimento: 400);
var carrinhoZPeca = new CarrinhoHgh15();
var extrusaoTrilhoZPeca = new Extrusao2020(Comprimento: 400);
// O suporte_u_carrinho_z, preso no topo do carrinho Z e centrado nele em altura, apoia em cima do tubo
// travessa, que fica a altura do espaçador abaixo da base das extrusões Y: o tubo carrega os carrinhos.
// Daí o centro do carrinho fica descidaCentroCarrinhoZ abaixo da base das extrusões Y (negativo: acima).
// A posição dele no trilho é a altura do gantry.
var espacadorTuboTravessaPeca = new EspacadorTuboTravessa(Largura: extrusaoSobTrilhoYPeca.Largura, Profundidade: 50, Altura: 10);
var suporteUCarrinhoZPeca = new SuporteUCarrinhoZ();
var descidaCentroCarrinhoZ = espacadorTuboTravessaPeca.Altura - suporteUCarrinhoZPeca.Altura / 2;
var zBaseTrilhosYMeioCurso = extrusaoSobTrilhoYPeca.Altura + descidaCentroCarrinhoZ + extrusaoTrilhoZPeca.Comprimento / 2 + extrusaoTrilhoZPeca.Altura;
const double posicaoGantryZ = -109.3;
var zBaseTrilhosY = zBaseTrilhosYMeioCurso + posicaoGantryZ;
// Leva um ponto calculado sobre o gantry para onde ele estaria no meio do curso: é por aqui que a
// estrutura fixa é posicionada a partir das peças móveis.
Point3D NoMeioDoCursoZ(Point3D p) => new Point3D(p.X, p.Y, p.Z - posicaoGantryZ);
// Espaçamento (centro a centro) entre os dois trilhos Y: igual à distância entre os dois últimos
// furos do trilho X — é por eles que o trilho MGN9 é parafusado diretamente nos carrinhos Y.
var espacamentoTrilhosY = trilhoXPeca.DistanciaEntreUltimosFuros;
var centroXTrilhoA = -espacamentoTrilhosY / 2;
var centroXTrilhoB = espacamentoTrilhosY / 2;
// --- Trilhos Y: 2x MGN15, correndo no sentido Y (sem rotação), lado a lado no X ---
// Posição (canto) de cada trilho Y; ajustada manualmente no editor — mantida em variáveis
// para que as extrusões 2020 de apoio (abaixo) sigam o mesmo alinhamento.
var trilhoYAX = centroXTrilhoA - trilhoYPeca.Largura / 2 - 12.276393;
var trilhoYAY = -trilhoYPeca.Comprimento / 2 - 12.947214;
var trilhoYBX = centroXTrilhoB - trilhoYPeca.Largura / 2 + 12.5;
var trilhoYBY = -trilhoYPeca.Comprimento / 2 - 12.5;
var trilhoYA = Add(trilhoYPeca, at: Placement.At(trilhoYAX, trilhoYAY, zBaseTrilhosY), name: "trilho_mgn15_y_a");
var trilhoYB = Add(trilhoYPeca, at: Placement.At(trilhoYBX, trilhoYBY, zBaseTrilhosY), name: "trilho_mgn15_y_b");
// Os dois carrinhos Y compartilham a mesma coordenada Y (a do carrinho B).
var carrinhoYY = -carrinhoYPeca.Comprimento / 2 - 12.5;
var carrinhoYA = Add(carrinhoYPeca, at: Placement.At(centroXTrilhoA - carrinhoYPeca.Largura / 2 - 12.5, carrinhoYY, zBaseTrilhosY), name: "carrinho_mgn15h_a");
var carrinhoYB = Add(carrinhoYPeca, at: Placement.At(centroXTrilhoB - carrinhoYPeca.Largura / 2 + 12.5, carrinhoYY, zBaseTrilhosY), name: "carrinho_mgn15h_b");
// --- Trilho X: MGN9 (250 mm), girado 90° para correr no sentido X, sobre o perfil 2020, com dois apoios de 3 mm ---
var alturaTopoCarrinhosY = zBaseTrilhosY + carrinhoYPeca.Altura;
// O trilho X não encosta no perfil sob ele: fica sobre dois apoios impressos de 3 mm (apoio_trilho_x_a/b),
// então ele, o carrinho X e tudo o que vai no carrinho partem desta altura, não do topo dos carrinhos Y.
var apoioTrilhoXPeca = new ApoioTrilhoX();
var zBaseTrilhoX = alturaTopoCarrinhosY + apoioTrilhoXPeca.Espessura;
// --- Placas de suporte impressas, uma parafusada no topo de cada carrinho MGN15H ---
// Base da placa (Z local = -5,5) encosta no topo do carrinho (16 acima da base dos trilhos Y); os 3 furos passantes
// alinham com a malha 25 × 25 dos furos M3 do topo do carrinho. As duas peças são giradas 180°
// e seus centros ficam deslocados meia-malha (12,5 mm) em X e Y, de modo que os 3 furos
// coincidam com 3 dos 4 furos M3 do carrinho (o 4º canto é o recorte da placa).
// A placa B é espelhada no eixo Y (EspelhadoNoEixoY), tornando-se a imagem especular da placa A.
var placaSuporteYA = Add(placaSuporteCarrinhoYPeca, at: Placement.At(centroXTrilhoA - 12.5, -12.5, alturaTopoCarrinhosY + 5.5, rotationZDegrees: 180), name: "placa_suporte_carrinho_y_a", color: "#00CC6A");
var placaSuporteYB = Add(placaSuporteCarrinhoYPeca with { EspelhadoNoEixoY = true }, at: Placement.At(centroXTrilhoB + 12.5, -12.5, alturaTopoCarrinhosY + 5.5, rotationZDegrees: 180), name: "placa_suporte_carrinho_y_b", color: "#00CC6A");
var trilhoX = Add(trilhoXPeca, at: Placement.At(-trilhoXPeca.Comprimento / 2, trilhoXPeca.Largura / 2, zBaseTrilhoX, rotationZDegrees: -90), name: "trilho_mgn9_x");
var carrinhoX = Add(carrinhoXPeca, at: Placement.At(-carrinhoXPeca.Comprimento / 2, carrinhoXPeca.Largura / 2, zBaseTrilhoX, rotationZDegrees: -90), name: "carrinho_mgn9c_x");
// Apoios do trilho X: só dois, sob o penúltimo furo de cada ponta (X = ±90), os mais afastados que ainda caem
// sobre o perfil; o trilho é preso por esses dois parafusos M3 para não haver cargas desiguais. Quadrados de
// 20 mm, cobrem a largura do perfil.
var xApoioTrilhoX = trilhoXPeca.DistanciaEntreUltimosFuros / 2 - 20;
var apoioTrilhoXA = Add(apoioTrilhoXPeca, at: Placement.At(-xApoioTrilhoX, 0, alturaTopoCarrinhosY), name: "apoio_trilho_x_a", color: "#00CC6A");
var apoioTrilhoXB = Add(apoioTrilhoXPeca, at: Placement.At(xApoioTrilhoX, 0, alturaTopoCarrinhosY), name: "apoio_trilho_x_b", color: "#00CC6A");
// --- Lados da extrusora e do motor em relação ao trilho X (plano Y = 0) ---
// Os dois subconjuntos ficam em lados opostos do trilho. Trocar os dois sinais abaixo inverte
// um pelo outro; a rotação de 180° em Z acompanha o sinal, porque as peças são simétricas em X
// e precisam continuar voltadas para o trilho depois de mudar de lado.
const double ladoExtrusoraY = 1; // extrusora em +Y
const double ladoMotorY = -1; // motor (e bloco da correia) em -Y
var rotacaoExtrusoraZ = ladoExtrusoraY > 0 ? 180.0 : 0.0;
var rotacaoMotorZ = ladoMotorY > 0 ? 0.0 : 180.0;
// --- Conexão bloco → suporte do hotend ---
// O suporte do hotend fica afastado do bloco de fixação pela espessura da conexão (em Y, para o lado
// da extrusora) e desnivelado para baixo; hotend e suporte acompanham as duas medidas.
// Conexão rápida em rabo de andorinha: a conexão inteira é o macho (trapézio em planta) e o suporte é a
// fêmea, com garras dos lados. O suporte entra por cima, desce pela conexão e assenta as garras na aba de
// apoio embaixo dela (as cabeças dos parafusos do bloco ficam embutidas, para a parede passar); um M3 × 16
// pela frente da parede trava, numa porca na conexão. A face de trás da parede do suporte encosta na conexão.
// As medidas do rabo e a altura da trava vêm da conexão (a folga fica no rasgo do suporte).
const double larguraSuporteHotend = 50; // corpo, parede e garras do suporte, e a aba de apoio da conexão
var conexaoBlocoSuporteHotendPeca = new ConexaoBlocoSuporteHotend(Espessura: 10, Desnivel: 20, AlturaBloco: blocoFixacaoPeca.Altura, LarguraApoio: larguraSuporteHotend);
// O hotend avança avancoHotendY para +Y em relação à parede do suporte, para o colar sair de baixo dela; o
// suporte cresce na frente na mesma medida, e a parede e as garras ficam onde estão.
const double avancoHotendY = 3.5;
var suporteHotendPeca = new SuporteHotendV6(Largura: larguraSuporteHotend, DistanciaYHotend: 23.0 - blocoFixacaoPeca.Comprimento / 2 + avancoHotendY,
    LarguraRabo: conexaoBlocoSuporteHotendPeca.Largura, ProfundidadeRabo: conexaoBlocoSuporteHotendPeca.Espessura,
    AnguloRabo: conexaoBlocoSuporteHotendPeca.AnguloRabo, FolgaRabo: conexaoBlocoSuporteHotendPeca.FolgaRabo,
    ZParafusoTrava: conexaoBlocoSuporteHotendPeca.ZParafusoTrava,
    AlturaParede: conexaoBlocoSuporteHotendPeca.ZCabecasParafusosBloco - 1);
var afastamentoSuporteHotendY = conexaoBlocoSuporteHotendPeca.Espessura;
// --- Hotend (V6 com bloco Volcano), pendurado sob o carrinho X ---
var alturaHotend = hotendPeca.AlturaBico + hotendPeca.AlturaBloco + hotendPeca.AlturaPescoco + hotendPeca.AlturaHeatsink;
var hotend = Add(hotendPeca, at: Placement.At(0, ladoExtrusoraY * (23 + avancoHotendY + afastamentoSuporteHotendY), zBaseTrilhoX - alturaHotend + 10 - conexaoBlocoSuporteHotendPeca.Desnivel, rotationZDegrees: rotacaoExtrusoraZ), name: "hotend_v6");
// --- Bloco impresso para fixação ao carrinho MGN9C ---
// Simétrico em Y (alojamentos de porca frontal e traseiro), então não muda com a inversão.
var blocoFixacao = Add(blocoFixacaoPeca, at: Placement.At(0, 0, zBaseTrilhoX + carrinhoXPeca.Altura), name: "bloco_fixacao_mgn9", color: "#00CC6A");
// --- Suporte impresso do Hotend V6 ---
var suporteHotend = Add(suporteHotendPeca, at: Placement.At(0, ladoExtrusoraY * (blocoFixacaoPeca.Comprimento / 2 + afastamentoSuporteHotendY), zBaseTrilhoX + carrinhoXPeca.Altura - conexaoBlocoSuporteHotendPeca.Desnivel, rotationZDegrees: rotacaoExtrusoraZ), name: "suporte_hotend_v6", color: "#00CC6A");
// A conexão encosta na face do bloco do lado da extrusora, com a base rente à do suporte; girada
// como o suporte, o −Y local (para o suporte) aponta para o lado da extrusora.
var conexaoBlocoSuporteHotend = Add(conexaoBlocoSuporteHotendPeca, at: Placement.At(0, ladoExtrusoraY * blocoFixacaoPeca.Comprimento / 2, zBaseTrilhoX + carrinhoXPeca.Altura - conexaoBlocoSuporteHotendPeca.Desnivel, rotationZDegrees: rotacaoExtrusoraZ), name: "conexao_bloco_suporte_hotend", color: "#00CC6A");
// --- Espaçador entre o suporte do hotend e o motor da extrusora (HGX-Lite) ---
// Chapa de 6 mm sobre o corpo do suporte, na frente da parede, para a extrusora passar por cima de uma peça que
// interfere no encaixe. Repete os furos do motor do suporte (o parafuso atravessa os dois) e tem um furo de Ø18
// coaxial com o colar do hotend.
var espacadorMotorSuporteHotendPeca = new EspacadorMotorSuporteHotend(Espessura: 6, Largura: suporteHotendPeca.Largura,
    ComprimentoTotal: suporteHotendPeca.ComprimentoTotal, EspessuraParede: suporteHotendPeca.EspessuraParede,
    DistanciaYHotend: suporteHotendPeca.DistanciaYHotend, DistanciaFurosMotorX: suporteHotendPeca.DistanciaFurosMotorX,
    DiametroFuroMotor: suporteHotendPeca.DiametroFuroMotor, DiametroFuroCentral: 18);
var espacadorMotorSuporteHotend = Add(espacadorMotorSuporteHotendPeca, at: Placement.At(0, 0, suporteHotendPeca.Altura).Then(suporteHotend.Placement), name: "espacador_motor_suporte_hotend", color: "#00CC6A");
// --- Probe: EndstopMecanicoXH (placa 20 × 20, furos a 15) de cabeça para baixo num suporte de rabo de andorinha ---
// O SuporteProbe usa a mesma conexão do suporte do hotend (mesmo rabo, mesma aba, mesma trava): para usar o probe,
// sai o suporte do hotend (com o hotend) e entra o do probe, no mesmo lugar. usarProbe escolhe qual dos dois a cena
// mostra; o outro fica escondido (e fora da exportação), mas continua calculado.
// Altura: o clique do endstop (a alavanca encostada no microswitch) fica elevacaoCliqueProbe acima de onde fica a ponta
// do bico (a altura do hotend, 80 mm, abaixo do topo do hotend no suporte dele), para a chapa ficar mais curta. A
// diferença entra como Z offset do probe no firmware.
const double elevacaoCliqueProbe = 20;
const bool usarProbe = false;
// Duas peças, para imprimir mais rápido: o SuporteProbe (só o rabo de andorinha, em pé) e a ChapaEndstopProbe (deitada),
// parafusada na frente da parede dele com três M3 em insertos, que leva o endstop. O do meio também
// é a trava: atravessa o inserto e rosqueia na porca da conexão.
var suporteProbePeca = new SuporteProbe(Largura: larguraSuporteHotend,
    LarguraRabo: conexaoBlocoSuporteHotendPeca.Largura, ProfundidadeRabo: conexaoBlocoSuporteHotendPeca.Espessura,
    AnguloRabo: conexaoBlocoSuporteHotendPeca.AnguloRabo, FolgaRabo: conexaoBlocoSuporteHotendPeca.FolgaRabo,
    ZParafusoTrava: conexaoBlocoSuporteHotendPeca.ZParafusoTrava,
    AlturaParede: conexaoBlocoSuporteHotendPeca.Altura);
var endstopProbePeca = new EndstopMecanicoXH();
// A faixa de cima da chapa termina 5 mm acima do furo do meio (a trava), mais baixa que a parede do suporte.
var chapaEndstopProbePeca = new ChapaEndstopProbe(AlturaTopo: suporteProbePeca.ZParafusoTrava + 5,
    XFurosChapa: suporteProbePeca.XFurosChapa, ZFurosChapa: suporteProbePeca.ZFurosChapa, ZParafusoTrava: suporteProbePeca.ZParafusoTrava,
    ZTopo: suporteHotendPeca.Altura, DistanciaClique: hotendPeca.AlturaTotal - elevacaoCliqueProbe, LarguraBraco: 25,
    DistanciaFurosEndstop: endstopProbePeca.DistanciaFuros, AlavancaAcionada: endstopProbePeca.AlturaClique);
var suporteProbe = Add(suporteProbePeca, at: suporteHotend.Placement, name: "suporte_probe", color: "#00CC6A");
// A chapa encosta na frente da parede do suporte (y local = −EspessuraParede).
var chapaEndstopProbe = Add(chapaEndstopProbePeca, at: Placement.At(0, -suporteProbePeca.EspessuraParede, 0).Then(suporteProbe.Placement), name: "chapa_endstop_probe", color: "#00CC6A");
// O endstop vira de cabeça para baixo (180° em X: alavanca para −Z) e gira −90° em Z para a face dos componentes
// (o X dele) ficar para a frente da chapa (−Y); a origem dele vai para a ponta dos espaçadores.
var virarEndstopProbe = Placement.Rotation(Vector3D.UnitX, 180).Then(Placement.Rotation(Vector3D.UnitZ, -90));
var endstop_probe = Add(endstopProbePeca, at: virarEndstopProbe.Then(Placement.At(chapaEndstopProbe.ToWorld(chapaEndstopProbePeca.OrigemEndstop), rotationZDegrees: rotacaoExtrusoraZ)), name: "endstop_probe");
suporteHotend.IsVisible = !usarProbe;
espacadorMotorSuporteHotend.IsVisible = !usarProbe;
hotend.IsVisible = !usarProbe;
suporteProbe.IsVisible = usarProbe;
chapaEndstopProbe.IsVisible = usarProbe;
endstop_probe.IsVisible = usarProbe;
// --- Extrusões de alumínio 2020: estrutura de apoio dos trilhos ---
// Extrusões sob os trilhos Y: 400 mm, crescendo só para +Y a partir da ponta -Y (que continua
// onde estava, junto ao carrinho Z e ao tubo travessa).
// (extrusaoSobTrilhoYPeca é declarada no topo, porque entra na referência de altura.)
// Comprimento suficiente só até encostar nos carrinhos Y, sem avançar sobre eles.
var extrusaoSobTrilhoXPeca = new Extrusao2020(Comprimento: espacamentoTrilhosY - carrinhoYPeca.Largura);
// Centradas sob o trilho Y correspondente em X (larguras diferentes); em Y, a ponta -Y fica um
// pouco antes do início do trilho e o comprimento total cresce apenas para +Y.
// Os trilhos Y passaram de 200 para 350 mm e cresceram 75 mm para cada lado, em torno do mesmo centro.
// A folga caiu de 100 para 25 mm para a ponta -Y das extrusões (e com ela toda a estrutura) não mudar
// de lugar: os trilhos começam sobre o tubo travessa.
const double folgaExtrusaoYAntesDoTrilho = 25;
// As extrusões recuam ainda recuoExtrusoesYParaMotoresY para −Y, até o lado dos motores Y, para eles se
// prenderem nelas. Só elas se movem: o resto (tubo, carrinhos Z, estrutura, motores) segue ancorado no
// ponto onde a ponta -Y delas ficava (ver cantoExtrusaoYA/B).
const double recuoExtrusoesYParaMotoresY = 30;
var extrusaoSobTrilhoYA = Add(extrusaoSobTrilhoYPeca, at: Placement.At(trilhoYAX + trilhoYPeca.Largura / 2 - extrusaoSobTrilhoYPeca.Largura / 2, trilhoYAY - folgaExtrusaoYAntesDoTrilho - recuoExtrusoesYParaMotoresY, zBaseTrilhosY - extrusaoSobTrilhoYPeca.Altura), name: "extrusao_2020_sob_trilho_y_a");
var extrusaoSobTrilhoYB = Add(extrusaoSobTrilhoYPeca, at: Placement.At(trilhoYBX + trilhoYPeca.Largura / 2 - extrusaoSobTrilhoYPeca.Largura / 2, trilhoYBY - folgaExtrusaoYAntesDoTrilho - recuoExtrusoesYParaMotoresY, zBaseTrilhosY - extrusaoSobTrilhoYPeca.Altura), name: "extrusao_2020_sob_trilho_y_b");
var extrusaoSobTrilhoX = Add(extrusaoSobTrilhoXPeca with { Comprimento = 208 }, at: Placement.At(-extrusaoSobTrilhoXPeca.Comprimento / 2 - 11, extrusaoSobTrilhoXPeca.Largura / 2, alturaTopoCarrinhosY - extrusaoSobTrilhoXPeca.Altura, rotationZDegrees: -90), name: "extrusao_2020_sob_trilho_x");
// --- Estrutura fixa: posição das verticais A e B (extrusao_2020_trilho_z_a/b) ---
// Os carrinhos Z são a parte móvel: levam o gantry inteiro (extrusões, trilhos Y e tudo o que está neles)
// para cima e para baixo; os trilhos Z ficam presos na estrutura da máquina, nas verticais traseiras
// internas (ver "Eixo Z", depois das verticais).
// carrinhoZPeca e descidaCentroCarrinhoZ são declarados no topo (referência de altura).
var zBaseExtrusoesY = zBaseTrilhosY - extrusaoSobTrilhoYPeca.Altura;
var zCentroCarrinhoZ = zBaseExtrusoesY - descidaCentroCarrinhoZ;
// Canto de referência de cada lado: face externa da extrusão, na altura da base dela e onde a ponta -Y
// ficava antes do recuo (recuoExtrusoesYParaMotoresY à frente da ponta atual). Tubo, estrutura e motores Y
// se posicionam a partir dele.
var cantoExtrusaoYA = extrusaoSobTrilhoYA.ToWorld(new Point3D(0, recuoExtrusoesYParaMotoresY, 0));
var cantoExtrusaoYB = extrusaoSobTrilhoYB.ToWorld(new Point3D(extrusaoSobTrilhoYPeca.Largura, recuoExtrusoesYParaMotoresY, 0));
// A largura da estrutura sai das travessas X de 400 mm (ver extrusao_2020_travessa_x_*): as faces externas
// das verticais ficam a esse comprimento uma da outra, e o vão entre a extrusão Y e a face interna da
// vertical de cada lado absorve o que sobra. O gantry não muda de largura.
var extrusaoTravessaXPeca = new Extrusao2020(Comprimento: 400);
var vaoExtrusaoYVertical = (extrusaoTravessaXPeca.Comprimento - (cantoExtrusaoYB.X - cantoExtrusaoYA.X) - 2 * extrusaoTrilhoZPeca.Largura) / 2;
// Em Y o centro das verticais fica avancoVerticaisAlemDoCanto à frente do canto de referência (é onde
// ficava o trilho Z, quando ele era preso nelas); em Z, centradas no carrinho Z com o gantry no meio do curso.
const double avancoVerticaisAlemDoCanto = 17;
var zCentroVerticais = NoMeioDoCursoZ(new Point3D(0, 0, zCentroCarrinhoZ)).Z;
// Centro da face interna (do lado do gantry) de cada vertical.
var centroFaceInternaVerticalA = new Point3D(cantoExtrusaoYA.X - vaoExtrusaoYVertical, cantoExtrusaoYA.Y + avancoVerticaisAlemDoCanto, zCentroVerticais);
var centroFaceInternaVerticalB = new Point3D(cantoExtrusaoYB.X + vaoExtrusaoYVertical, cantoExtrusaoYB.Y + avancoVerticaisAlemDoCanto, zCentroVerticais);
// --- Extrusões 2020 verticais (400 mm) ---
// Deitar o perfil (giro de 90° em X) leva o comprimento (Y local) para Z do mundo, o X local continua X e
// o Z local vai para −Y — daí o +Altura/2 em Y. A seção é simétrica, então os dois lados usam o mesmo giro.
// (extrusaoTrilhoZPeca é declarada no topo, porque entra na referência de altura.)
var deitarExtrusaoTrilhoZ = Placement.Rotation(Vector3D.UnitX, 90);
// --- Base: 2 extrusões de 450 mm deitadas em Y (extrusao_2020_base_y_*), sob a ponta das verticais ---
// Partem da posição de uma vertical e giram −90° em X em torno da aresta de baixo, face −Y, da vertical do
// lado B: assim vão para +Y apoiadas sob a ponta das verticais. As duas usam o mesmo pivô, e por isso a do
// lado A (cuja vertical fica 0,45 mm mais para −Y) acaba 0,45 mm mais alta. O X do pivô não importa num giro
// em X. Eram de 400 mm; com 450 a frente avança 50 mm (as verticais frontais vão junto).
var extrusaoBaseYPeca = new Extrusao2020(Comprimento: 450);
var pivoExtrusoesDeitadas = new Point3D(centroFaceInternaVerticalB.X + extrusaoTrilhoZPeca.Largura, centroFaceInternaVerticalB.Y - extrusaoTrilhoZPeca.Altura / 2, centroFaceInternaVerticalB.Z - extrusaoTrilhoZPeca.Comprimento / 2);
var extrusaoTrilhoZA = Add(extrusaoTrilhoZPeca, at: deitarExtrusaoTrilhoZ.Then(Placement.At(centroFaceInternaVerticalA.X - extrusaoTrilhoZPeca.Largura, centroFaceInternaVerticalA.Y + extrusaoTrilhoZPeca.Altura / 2, centroFaceInternaVerticalA.Z - extrusaoTrilhoZPeca.Comprimento / 2)), name: "extrusao_2020_trilho_z_a");
var extrusao_2020_base_y_a = Add(extrusaoBaseYPeca, at: deitarExtrusaoTrilhoZ.Then(Placement.At(centroFaceInternaVerticalA.X - extrusaoTrilhoZPeca.Largura, centroFaceInternaVerticalA.Y + extrusaoTrilhoZPeca.Altura / 2, centroFaceInternaVerticalA.Z - extrusaoTrilhoZPeca.Comprimento / 2)).Then(Placement.RotationAbout(pivoExtrusoesDeitadas, Vector3D.UnitX, -90)).Then(Placement.Translate(new Vector3D(0, -40, 0))), name: "extrusao_2020_base_y_a");
var extrusaoTrilhoZB = Add(extrusaoTrilhoZPeca, at: deitarExtrusaoTrilhoZ.Then(Placement.At(centroFaceInternaVerticalB.X, centroFaceInternaVerticalB.Y + extrusaoTrilhoZPeca.Altura / 2, centroFaceInternaVerticalB.Z - extrusaoTrilhoZPeca.Comprimento / 2)), name: "extrusao_2020_trilho_z_b");
var extrusao_2020_base_y_b = Add(extrusaoBaseYPeca, at: deitarExtrusaoTrilhoZ.Then(Placement.At(centroFaceInternaVerticalB.X, centroFaceInternaVerticalB.Y + extrusaoTrilhoZPeca.Altura / 2, centroFaceInternaVerticalB.Z - extrusaoTrilhoZPeca.Comprimento / 2)).Then(Placement.RotationAbout(pivoExtrusoesDeitadas, Vector3D.UnitX, -90)).Then(Placement.Translate(new Vector3D(0, -40, 0))), name: "extrusao_2020_base_y_b");
// --- Segundo par de verticais, para trás (−Y, para longe da mesa) ---
// Cópias das verticais A e B, só deslocadas em Y, na mesma altura, com vaoVerticaisTraseiras de vão livre
// entre as faces (o deslocamento soma a espessura do perfil em Y). As _copia1 ficam 110 mm para dentro em X
// e levam os trilhos Z.
const double vaoVerticaisTraseiras = 20;
var recuoVerticaisTraseiras = vaoVerticaisTraseiras + extrusaoTrilhoZPeca.Altura;
var extrusao_2020_trilho_z_a_traseira = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZA.Placement.Then(Placement.Translate(new Vector3D(0, -recuoVerticaisTraseiras, 0))), name: "extrusao_2020_trilho_z_a_traseira");
var extrusao_2020_trilho_z_a_traseira_copia1 = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZA.Placement.Then(Placement.Translate(new Vector3D(110, -recuoVerticaisTraseiras, 0))), name: "extrusao_2020_trilho_z_a_traseira_copia1");
var extrusao_2020_trilho_z_b_traseira = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZB.Placement.Then(Placement.Translate(new Vector3D(0, -recuoVerticaisTraseiras, 0))), name: "extrusao_2020_trilho_z_b_traseira");
var extrusao_2020_trilho_z_b_traseira_copia1 = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZB.Placement.Then(Placement.Translate(new Vector3D(-110, -recuoVerticaisTraseiras, 0))), name: "extrusao_2020_trilho_z_b_traseira_copia1");
// --- Eixo Z: 2x trilho HGR15 vertical na face +Y das verticais traseiras internas, carrinho HGH15 voltado para +Y ---
// A base de cada trilho encosta na face +Y (a da frente) da extrusao_2020_trilho_z_*_traseira_copia1,
// centrado nela em X e em Z. O carrinho corre nele com o topo (face de fixação) voltado para +Y, para o
// tubo travessa, que fica vaoCarrinhoZTubo à frente dele (ver tubo_travessa).
// Carrinho e trilho de pé: o giro de 90° em X leva o comprimento (Y local) para Z do mundo e o Z local para
// −Y; o giro de 180° em Z vira o topo para +Y (e o X local para −X, daí o +Largura/2 para centrar).
var trilhoZPeca = new TrilhoHgr15(Comprimento: 300);
var deitarCarrinhoZ = Placement.Rotation(Vector3D.UnitX, 90);
var centroFaceFrenteVerticalTrilhoZA = extrusao_2020_trilho_z_a_traseira_copia1.ToWorld(new Point3D(extrusaoTrilhoZPeca.Largura / 2, extrusaoTrilhoZPeca.Comprimento / 2, 0));
var centroFaceFrenteVerticalTrilhoZB = extrusao_2020_trilho_z_b_traseira_copia1.ToWorld(new Point3D(extrusaoTrilhoZPeca.Largura / 2, extrusaoTrilhoZPeca.Comprimento / 2, 0));
var carrinhoZA = Add(carrinhoZPeca, at: deitarCarrinhoZ.Then(Placement.At(centroFaceFrenteVerticalTrilhoZA.X + carrinhoZPeca.Largura / 2, centroFaceFrenteVerticalTrilhoZA.Y, zCentroCarrinhoZ - carrinhoZPeca.Comprimento / 2, rotationZDegrees: 180)), name: "carrinho_hgh15_z_a");
var carrinhoZB = Add(carrinhoZPeca, at: deitarCarrinhoZ.Then(Placement.At(centroFaceFrenteVerticalTrilhoZB.X + carrinhoZPeca.Largura / 2, centroFaceFrenteVerticalTrilhoZB.Y, zCentroCarrinhoZ - carrinhoZPeca.Comprimento / 2, rotationZDegrees: 180)), name: "carrinho_hgh15_z_b");
// Trilho no canal do carrinho e centrado nele (meio do curso): a origem do trilho é o ponto local
// (RecuoTrilho, meio do carrinho − meio do trilho, 0) do carrinho, com a mesma orientação.
var origemTrilhoNoCarrinhoZ = new Point3D(carrinhoZPeca.RecuoTrilho, (carrinhoZPeca.Comprimento - trilhoZPeca.Comprimento) / 2, 0);
// O trilho é fixo: centrado no carrinho com o gantry no meio do curso, não onde o carrinho está agora.
var trilhoZA = Add(trilhoZPeca, at: deitarCarrinhoZ.Then(Placement.At(NoMeioDoCursoZ(carrinhoZA.ToWorld(origemTrilhoNoCarrinhoZ)), rotationZDegrees: 180)), name: "trilho_hgr15_z_a");
var trilhoZB = Add(trilhoZPeca, at: deitarCarrinhoZ.Then(Placement.At(NoMeioDoCursoZ(carrinhoZB.ToWorld(origemTrilhoNoCarrinhoZ)), rotationZDegrees: 180)), name: "trilho_hgr15_z_b");
// --- Terceiro par de verticais, na outra ponta (+Y) das extrusões da base ---
// Cópias das verticais A e B deslocadas só em Y, até a face +Y delas ficar rente ao fim da extrusão da
// base do mesmo lado. O fim dela é o topo da vertical antes do giro (y local = Comprimento); a face +Y da
// vertical é a origem dela (o z local vai para −Y).
var yFimDeitadaA = extrusao_2020_base_y_a.ToWorld(new Point3D(0, extrusaoBaseYPeca.Comprimento, 0)).Y;
var yFimDeitadaB = extrusao_2020_base_y_b.ToWorld(new Point3D(0, extrusaoBaseYPeca.Comprimento, 0)).Y;
var extrusao_2020_trilho_z_a_frontal = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZA.Placement.Then(Placement.Translate(new Vector3D(0, yFimDeitadaA - extrusaoTrilhoZA.ToWorld(Point3D.Origin).Y, 0))), name: "extrusao_2020_trilho_z_a_frontal");
var extrusao_2020_trilho_z_b_frontal = Add(extrusaoTrilhoZPeca, at: extrusaoTrilhoZB.Placement.Then(Placement.Translate(new Vector3D(0, yFimDeitadaB - extrusaoTrilhoZB.ToWorld(Point3D.Origin).Y, 0))), name: "extrusao_2020_trilho_z_b_frontal");
// --- Topo: 2 extrusões de 450 mm em Y sobre as verticais (extrusao_2020_topo_y_*) ---
// Iguais às da base, só levantadas até a face de baixo encostar no topo das verticais do mesmo lado.
var zTopoVerticalA = extrusaoTrilhoZA.ToWorld(new Point3D(0, extrusaoTrilhoZPeca.Comprimento, 0)).Z;
var zTopoVerticalB = extrusaoTrilhoZB.ToWorld(new Point3D(0, extrusaoTrilhoZPeca.Comprimento, 0)).Z;
var extrusao_2020_topo_y_a = Add(extrusaoBaseYPeca, at: extrusao_2020_base_y_a.Placement.Then(Placement.Translate(new Vector3D(0, 0, zTopoVerticalA - extrusao_2020_base_y_a.ToWorld(Point3D.Origin).Z))), name: "extrusao_2020_topo_y_a");
var extrusao_2020_topo_y_b = Add(extrusaoBaseYPeca, at: extrusao_2020_base_y_b.Placement.Then(Placement.Translate(new Vector3D(0, 0, zTopoVerticalB - extrusao_2020_base_y_b.ToWorld(Point3D.Origin).Z))), name: "extrusao_2020_topo_y_b");
// --- Travessas X: as 4 extrusões de 400 mm que eram a base e o topo em Y amarram a estrutura em X ---
// Cada uma vai da face externa da vertical A à da B (é ela que dá a largura da estrutura, ver
// vaoExtrusaoYVertical). Giradas −90° em Z: o Y local (comprimento) aponta para +X e o X local para
// −Y, então a origem é o canto da face +Y.
//  - Fundo: na face de trás das verticais traseiras, no lugar do painel. O vão de 20 mm entre as traseiras
//    e as verticais do trilho não serve: o tubo travessa (no fundo do curso Z), o motor Z e o fuso passam
//    por ele. Encostam na traseira A; a B, 0,45 mm mais para a frente, fica com essa folga. A da base fica
//    na ponta de baixo das verticais e a do topo na ponta de cima.
//  - Frente: por dentro, encostadas na face de trás das verticais frontais. A da base apoia nas extrusões
//    da base e a do topo fica sob as do topo.
var xFaceExternaVerticalA = extrusaoTrilhoZA.ToWorld(Point3D.Origin).X;
var zBaseVerticais = extrusaoTrilhoZA.ToWorld(Point3D.Origin).Z;
var yFaceTrasTraseiras = Math.Min(extrusao_2020_trilho_z_a_traseira.ToWorld(new Point3D(0, 0, extrusaoTrilhoZPeca.Altura)).Y, extrusao_2020_trilho_z_b_traseira.ToWorld(new Point3D(0, 0, extrusaoTrilhoZPeca.Altura)).Y);
var yFaceTrasFrontais = Math.Min(yFimDeitadaA, yFimDeitadaB) - extrusaoTrilhoZPeca.Altura;
var zTopoBase = Math.Max(extrusao_2020_base_y_a.ToWorld(new Point3D(0, 0, extrusaoBaseYPeca.Altura)).Z, extrusao_2020_base_y_b.ToWorld(new Point3D(0, 0, extrusaoBaseYPeca.Altura)).Z);
var zBaseTopo = Math.Min(zTopoVerticalA, zTopoVerticalB);
var extrusao_2020_travessa_x_fundo_base = Add(extrusaoTravessaXPeca, at: Placement.At(xFaceExternaVerticalA, yFaceTrasTraseiras, zBaseVerticais, rotationZDegrees: -90), name: "extrusao_2020_travessa_x_fundo_base");
var extrusao_2020_travessa_x_fundo_topo = Add(extrusaoTravessaXPeca, at: Placement.At(xFaceExternaVerticalA, yFaceTrasTraseiras, zBaseTopo - extrusaoTravessaXPeca.Altura, rotationZDegrees: -90), name: "extrusao_2020_travessa_x_fundo_topo");
var extrusao_2020_travessa_x_frente_base = Add(extrusaoTravessaXPeca, at: Placement.At(xFaceExternaVerticalA, yFaceTrasFrontais, zTopoBase, rotationZDegrees: -90), name: "extrusao_2020_travessa_x_frente_base");
var extrusao_2020_travessa_x_frente_topo = Add(extrusaoTravessaXPeca, at: Placement.At(xFaceExternaVerticalA, yFaceTrasFrontais, zBaseTopo - extrusaoTravessaXPeca.Altura, rotationZDegrees: -90), name: "extrusao_2020_travessa_x_frente_topo");
// --- Cantoneira impressa que amarra a placa do carrinho Y ao perfil 2020 transversal ---
// Origem na interseção de três planos da montagem: face interna da placa A (a placa é girada
// 180°, logo sua face local x = -16 vira +16), face lateral -Y do perfil (é para esse lado que
// apontam os furos com porca da placa) e meia-altura do perfil, que é a altura do rasgo T.
// O bloco_conexao_motor_2020 usa a mesma face, mas no centro do perfil (X de -20 a 20), longe
// da faixa desta cantoneira.
// A do lado B é a imagem especular da do lado A (cresce em -X a partir da face daquela placa).
var cantoneiraPlacaExtrusaoPeca = new CantoneiraPlacaExtrusao2020();
var xFaceInternaPlacaA = centroXTrilhoA - 12.5 + 16;
var xFaceInternaPlacaB = centroXTrilhoB + 12.5 - 16;
var yFaceFrontalExtrusaoX = -extrusaoSobTrilhoXPeca.Largura / 2;
var zMeioExtrusaoX = alturaTopoCarrinhosY - extrusaoSobTrilhoXPeca.Altura / 2;
var cantoneiraPlacaExtrusaoA = Add(cantoneiraPlacaExtrusaoPeca, at: Placement.At(xFaceInternaPlacaA, yFaceFrontalExtrusaoX, zMeioExtrusaoX), name: "cantoneira_placa_extrusao_a", color: "#00CC6A");
var cantoneiraPlacaExtrusaoB = Add(cantoneiraPlacaExtrusaoPeca with { EspelhadoNoEixoX = true }, at: Placement.At(xFaceInternaPlacaB, yFaceFrontalExtrusaoX, zMeioExtrusaoX), name: "cantoneira_placa_extrusao_b", color: "#00CC6A");
// --- Motor NEMA17, montado mais baixo, ao lado do carrinho X, apoiado em cima da extrusão 2020 ---
var topoExtrusaoSobTrilhoX = alturaTopoCarrinhosY;
// Centralizado no perfil de alumínio 2020 (extrusao_2020_sob_trilho_x), cujo centro em X é 0.
var xMotorNema17 = 0;
// com o blocoConexaoMotorPeca de 8 mm de profundidade encaixado entre a extrusão e o suporte;
// a placa avança para fora dela (lado do motor), de modo que o motor (pendurado por baixo da
// placa) fique ao lado da extrusão, não sobre ela.
var faceLateralYExtrusaoSobTrilhoX = extrusaoSobTrilhoXPeca.Largura / 2;
var yBlocoConexao = ladoMotorY * (faceLateralYExtrusaoSobTrilhoX + blocoConexaoMotorPeca.Profundidade / 2);
var zBlocoConexao = topoExtrusaoSobTrilhoX - extrusaoSobTrilhoXPeca.Altura;
var blocoConexaoMotor = Add(blocoConexaoMotorPeca, at: Placement.At(xMotorNema17, yBlocoConexao, zBlocoConexao, rotationZDegrees: rotacaoMotorZ), name: "bloco_conexao_motor_2020", color: "#00CC6A");
var yMotorSuporte = ladoMotorY * (faceLateralYExtrusaoSobTrilhoX + blocoConexaoMotorPeca.Profundidade + suporteMotorNema17Peca.ComprimentoFrente);
var zSuporteMotor = zBlocoConexao + blocoConexaoMotorPeca.AlturaFurosSuporteZ - suporteMotorNema17Peca.Espessura / 2.0;
var suporteMotorNema17 = Add(suporteMotorNema17Peca, at: Placement.At(xMotorNema17, yMotorSuporte, zSuporteMotor, rotationZDegrees: rotacaoMotorZ), name: "suporte_motor_nema17", color: "#00CC6A");
// Motor voltado para cima (eixo em +Z, orientação normal da peça), mas pendurado por baixo do
// suporte: os furos de fixação do motor ficam na face de cima (lado do eixo/boss), então é essa
// face que precisa encostar na base do suporte — o corpo do motor fica por baixo, pendurado, e o
// eixo sobe através do furo de alívio central, se projetando por cima do suporte.
var alturaMontagemMotor = zSuporteMotor - motorNema17Peca.Comprimento;
var motorNema17 = Add(motorNema17Peca, at: Placement.At(xMotorNema17, yMotorSuporte, alturaMontagemMotor, rotationZDegrees: rotacaoMotorZ), name: "motor_nema17");
// --- Espaçador cilíndrico de 15 mm, apoiado no topo do suporte e alinhado ao furo_motor_1 ---
// O furo passante do espaçador tem o MESMO diâmetro dos furos de fixação do motor (mesmo vazio)
// e fica exatamente sobre o furo_motor_1 do suporte; o corpo do cilindro é deslocado em relação
// ao furo (furo fora de centro), crescendo na diagonal para o centro da placa, para o cilindro
// inteiro caber sobre ela. O furo do furo_motor_1, em coordenadas locais do suporte, é o canto
// -X/-Y do padrão de furos do motor.
var cilindroEspacadorMotorPeca = new CilindroEspacadorMotor(Altura: 15, DiametroFuro: suporteMotorNema17Peca.DiametroFuroMotor);
var furoMotor1Local = new Point3D(-suporteMotorNema17Peca.PassoFurosMotor / 2, -suporteMotorNema17Peca.PassoFurosMotor / 2, 0);
var furoMotor1Mundo = suporteMotorNema17.ToWorld(furoMotor1Local);
// O deslocamento do furo é no +X local da peça; girando 225° ele aponta para -X/-Y do mundo,
// ou seja, do furo para o centro da placa (o suporte é girado 180°, então o canto fica em +X/+Y).
var rotacaoEspacadorMotorZ = 225.0;
var deslocamentoEspacadorMotor = Placement.RotationZ(rotacaoEspacadorMotorZ).ApplyVector(new Vector3D(cilindroEspacadorMotorPeca.DeslocamentoFuro, 0, 0));
var zTopoSuporteMotor = zSuporteMotor + suporteMotorNema17Peca.Espessura;
var cilindroEspacadorMotor = Add(cilindroEspacadorMotorPeca with { DiametroExterno = 5.9 }, at: Placement.At(furoMotor1Mundo.X - deslocamentoEspacadorMotor.X, furoMotor1Mundo.Y - deslocamentoEspacadorMotor.Y, zTopoSuporteMotor, rotationZDegrees: rotacaoEspacadorMotorZ), name: "cilindro_espacador_motor", color: "#00CC6A");
// --- Segundo espaçador, no furo_motor_2: a imagem do primeiro pelo plano X do motor ---
// Os dois ficam nos furos do lado do trilho X e desviam os dois ramos da correia que saem da polia
// para os rolamentos presos no porca_inferior_2 das placas de suporte A e B. O furo_motor_2 é o
// canto +X/−Y local do suporte, que com o giro de 180° cai em −X/+Y do mundo; por isso o corpo
// cresce para +X/−Y em relação ao furo (giro de 315°), espelhando os 225° do primeiro.
var furoMotor2Local = new Point3D(suporteMotorNema17Peca.PassoFurosMotor / 2, -suporteMotorNema17Peca.PassoFurosMotor / 2, 0);
var furoMotor2Mundo = suporteMotorNema17.ToWorld(furoMotor2Local);
var rotacaoEspacadorMotor2Z = 315.0;
var deslocamentoEspacadorMotor2 = Placement.RotationZ(rotacaoEspacadorMotor2Z).ApplyVector(new Vector3D(cilindroEspacadorMotor.Part.DeslocamentoFuro, 0, 0));
var cilindroEspacadorMotor2 = Add(cilindroEspacadorMotor.Part, at: Placement.At(furoMotor2Mundo.X - deslocamentoEspacadorMotor2.X, furoMotor2Mundo.Y - deslocamentoEspacadorMotor2.Y, zTopoSuporteMotor, rotationZDegrees: rotacaoEspacadorMotor2Z), name: "cilindro_espacador_motor_2", color: "#00CC6A");
// --- Bloco de pressao da correia (belt), fixado na lateral do bloco_fixacao_mgn9 ---
// Acompanha o lado do motor: a correia vem da polia e o rebaixo inferior do bloco existe
// justamente para passar livre do bloco_conexao_motor_2020. A peça já traz o rebaixo cilíndrico
// do topo (furo_vertical) para alojar a cabeça dos parafusos M3 dos dois furos verticais.
var blocoFixacaoBeltPeca = new BlocoFixacaoBelt();
var blocoFixacaoBelt = Add(blocoFixacaoBeltPeca, at: Placement.At(0, 0, zBaseTrilhoX + carrinhoXPeca.Altura, rotationZDegrees: rotacaoMotorZ), name: "bloco_fixacao_belt", color: "#00CC6A");
// --- Altura da correia do eixo X ---
// A correia de 6 mm corre apoiada no fundo do vão da garra do bloco_fixacao_belt: é o carrinho que
// fixa essa altura, e a polia e os rolamentos se alinham a ela.
const double larguraCorreiaX = 6;
var zFundoVaoGarraBelt = blocoFixacaoBelt.ToWorld(new Point3D(0, 0, blocoFixacaoBeltPeca.AlturaCorpo - blocoFixacaoBeltPeca.AlturaCorreia)).Z;
var zCentroCorreiaX = zFundoVaoGarraBelt + larguraCorreiaX / 2;
// --- Polia GT2 de 24 dentes do eixo X: 10 mm, sem cubo (correia de 6 mm) ---
// No eixo do motor, com a faixa dentada centrada na correia (fica 4 mm acima do topo do suporte),
// na mesma faixa de altura dos dois espaçadores que desviam a correia.
var poliaXPeca = new PoliaGt2(Dentes: 24, Altura: 10);
var zBasePoliaX = zCentroCorreiaX - (poliaXPeca.AlturaCubo + poliaXPeca.EspessuraFlange + poliaXPeca.LarguraDentes / 2);
var poliaX = Add(poliaXPeca, at: Placement.At(xMotorNema17, yMotorSuporte, zBasePoliaX), name: "polia_gt2_x");
// --- Rolamentos da correia do eixo X ---
// Os rolamentos que desviam a correia ficam centrados nela, sempre aos pares costas com costas
// (flanges para fora), para a correia de 6 mm correr entre as duas flanges:
//  - nas pontas, um par de F623ZZ (8 mm, 6 mm entre flanges) no C de cada suporte_rolamentos_correia,
//    preso pelo rasgo da parede do bloco_ficacao_belt_vao_correia do mesmo lado (ver abaixo);
//  - nos dois espaçadores do suporte do motor: dois F686ZZ (10 mm, 7,8 mm entre flanges) sobre o
//    corpo Ø5,9 do espaçador, apoiados numa arruela no topo do suporte — um só deixava 3,9 mm
//    acima da flange. Como o furo do espaçador é excêntrico, girá-lo pelo sextavado desloca os
//    rolamentos e tensiona a correia.
var rolamentoF623Peca = Rolamento.F623ZZ;
var zBaseRolamentosPlaca = zCentroCorreiaX - rolamentoF623Peca.Largura;
// --- Conexão da correia às placas A e B: garra de correia + parede + fixação superior ---
// A face de apoio da peça (y = 0 local) encosta na face externa da placa e o topo da garra fica
// rente ao topo da placa. O plano de simetria da garra (x = 0 local) fica no eixo da fixacao_x_6
// da placa (y = 2 local da placa), que atravessa a garra; os furos da fixação superior caem sobre
// furo_fixacao_carrinho_1 e furo_fixacao_carrinho_2. O +Y local (para fora da garra) aponta para
// longe da placa: girado 90° em Z na A (−X do mundo) e −90° na B (+X).
// A placa B é a imagem da A pelo plano X = 0, e o bloco também: a única coisa assimétrica nele é o
// DeslocamentoFurosFixacao (furos e rasgos), que troca de sinal.
var sxPlacaSuporteYA = placaSuporteYA.Part.EspelhadoNoEixoY ? -1.0 : 1.0;
var sxPlacaSuporteYB = placaSuporteYB.Part.EspelhadoNoEixoY ? -1.0 : 1.0;
var topoPlacaSuporteYA = placaSuporteYA.ToWorld(new Point3D(0, 0, 5.5));
var blocoFicacaoBeltVaoCorreiaPeca = new BlocoFicacaoBeltVaoCorreia();
var blocoFicacaoBeltVaoCorreiaPecaB = blocoFicacaoBeltVaoCorreiaPeca with
{
    DeslocamentoFurosFixacao = -blocoFicacaoBeltVaoCorreiaPeca.DeslocamentoFurosFixacao
};
var fixacaoX6PlacaA = placaSuporteYA.ToWorld(new Point3D(16 * sxPlacaSuporteYA, 2, 0));
var fixacaoX6PlacaB = placaSuporteYB.ToWorld(new Point3D(16 * sxPlacaSuporteYB, 2, 0));
var zBlocoFicacaoBeltVaoCorreia = topoPlacaSuporteYA.Z - blocoFicacaoBeltVaoCorreiaPeca.Altura;
var blocoFicacaoBeltVaoCorreiaA = Add(blocoFicacaoBeltVaoCorreiaPeca, at: Placement.At(fixacaoX6PlacaA.X, fixacaoX6PlacaA.Y, zBlocoFicacaoBeltVaoCorreia, rotationZDegrees: 90), name: "bloco_ficacao_belt_vao_correia_a", color: "#00CC6A");
var blocoFicacaoBeltVaoCorreiaB = Add(blocoFicacaoBeltVaoCorreiaPecaB, at: Placement.At(fixacaoX6PlacaB.X, fixacaoX6PlacaB.Y, zBlocoFicacaoBeltVaoCorreia, rotationZDegrees: -90), name: "bloco_ficacao_belt_vao_correia_b", color: "#00CC6A");
// --- Suportes em C dos rolamentos das pontas ---
// A haste encosta na face interna da parede do bloco, no rasgo do lado dos rolamentos (rasgo_1 na A,
// rasgo_2 na B, que é a imagem dele), e avança sobre a placa até o C. Um M3 vem de fora da parede,
// passa pelo rasgo e rosqueia na porca da haste. O suporte fica na altura da correia: o parafuso cai
// no meio do curso do rasgo (AlturaParafuso, calculado pela peça), dentro do rasgo (ZRasgo ± RasgoMeiaAltura).
var suporteRolamentosCorreiaPeca = new SuporteRolamentosCorreia(AlturaRolamentos: 2 * rolamentoF623Peca.Largura);
var rasgoRolamentosA = blocoFicacaoBeltVaoCorreiaA.ToWorld(new Point3D(blocoFicacaoBeltVaoCorreiaPeca.XRasgo1, 0, 0));
var rasgoRolamentosB = blocoFicacaoBeltVaoCorreiaB.ToWorld(new Point3D(blocoFicacaoBeltVaoCorreiaPecaB.XRasgo2, 0, 0));
var suporteRolamentosCorreiaA = Add(suporteRolamentosCorreiaPeca, at: Placement.At(rasgoRolamentosA.X, rasgoRolamentosA.Y, zBaseRolamentosPlaca), name: "suporte_rolamentos_correia_a", color: "#00CC6A");
var suporteRolamentosCorreiaB = Add(suporteRolamentosCorreiaPeca, at: Placement.At(rasgoRolamentosB.X, rasgoRolamentosB.Y, zBaseRolamentosPlaca, rotationZDegrees: 180), name: "suporte_rolamentos_correia_b", color: "#00CC6A");
var eixoRolamentosPlacaA = suporteRolamentosCorreiaA.ToWorld(suporteRolamentosCorreiaPeca.EixoRolamentos);
var eixoRolamentosPlacaB = suporteRolamentosCorreiaB.ToWorld(suporteRolamentosCorreiaPeca.EixoRolamentos);
var rolamentoPlacaAInferior = Add(rolamentoF623Peca, at: Placement.At(eixoRolamentosPlacaA), name: "rolamento_f623_placa_a_inferior");
var rolamentoPlacaASuperior = Add(rolamentoF623Peca with { FlangeNoTopo = true }, at: Placement.At(eixoRolamentosPlacaA.X, eixoRolamentosPlacaA.Y, eixoRolamentosPlacaA.Z + rolamentoF623Peca.Largura), name: "rolamento_f623_placa_a_superior");
var rolamentoPlacaBInferior = Add(rolamentoF623Peca, at: Placement.At(eixoRolamentosPlacaB), name: "rolamento_f623_placa_b_inferior");
var rolamentoPlacaBSuperior = Add(rolamentoF623Peca with { FlangeNoTopo = true }, at: Placement.At(eixoRolamentosPlacaB.X, eixoRolamentosPlacaB.Y, eixoRolamentosPlacaB.Z + rolamentoF623Peca.Largura), name: "rolamento_f623_placa_b_superior");
// Rolamento do espaçador: coaxial com o CORPO do espaçador (a origem dele), não com o furo.
var rolamentoF686Peca = Rolamento.F686ZZ;
var zBaseRolamentosEspacador = zCentroCorreiaX - rolamentoF686Peca.Largura;
var arruelaRolamentoEspacadorPeca = new ArruelaEspacadora(Altura: zBaseRolamentosEspacador - zTopoSuporteMotor, DiametroFuro: cilindroEspacadorMotor.Part.DiametroExterno + 0.3, DiametroExterno: 10, DiametroColar: 7.5);
var centroEspacadorMotor1 = cilindroEspacadorMotor.ToWorld(Point3D.Origin);
var centroEspacadorMotor2 = cilindroEspacadorMotor2.ToWorld(Point3D.Origin);
var arruelaRolamentoEspacador1 = Add(arruelaRolamentoEspacadorPeca, at: Placement.At(centroEspacadorMotor1), name: "arruela_rolamento_espacador_1", color: "#00CC6A");
var arruelaRolamentoEspacador2 = Add(arruelaRolamentoEspacadorPeca, at: Placement.At(centroEspacadorMotor2), name: "arruela_rolamento_espacador_2", color: "#00CC6A");
var rolamentoEspacador1Inferior = Add(rolamentoF686Peca, at: Placement.At(centroEspacadorMotor1.X, centroEspacadorMotor1.Y, zBaseRolamentosEspacador), name: "rolamento_f686_espacador_1_inferior");
var rolamentoEspacador1Superior = Add(rolamentoF686Peca with { FlangeNoTopo = true }, at: Placement.At(centroEspacadorMotor1.X, centroEspacadorMotor1.Y, zBaseRolamentosEspacador + rolamentoF686Peca.Largura), name: "rolamento_f686_espacador_1_superior");
var rolamentoEspacador2Inferior = Add(rolamentoF686Peca, at: Placement.At(centroEspacadorMotor2.X, centroEspacadorMotor2.Y, zBaseRolamentosEspacador), name: "rolamento_f686_espacador_2_inferior");
var rolamentoEspacador2Superior = Add(rolamentoF686Peca with { FlangeNoTopo = true }, at: Placement.At(centroEspacadorMotor2.X, centroEspacadorMotor2.Y, zBaseRolamentosEspacador + rolamentoF686Peca.Largura), name: "rolamento_f686_espacador_2_superior");
// --- Correia GT2 do eixo X ---
// Tira lisa (sem os dentes) varrida pela linha de centro da correia, no plano zCentroCorreiaX, de
// uma ponta presa na garra do bloco_fixacao_belt até a outra:
//   garra (−X) → rolamentos da placa A → espaçador 2 → polia → espaçador 1 → rolamentos da placa B → garra (+X)
// Espaçadores e polia formam um ômega: a correia abraça a polia pelos dentes e passa pelas costas
// nos rolamentos dos espaçadores. Em cada garra a correia entra pelo canal encostada na parede, dá
// a volta no parafuso, contorna o nariz e a ponta volta pelo canal como segunda camada. A espessura
// de 1,2 mm faz as duas camadas caberem no canal de 2,45 mm.
// Os sentidos das voltas (vistos de +Z) e o lado da garra de cada ponta valem para o motor em −Y
// (garra girada 180°: a metade +X local dela fica do lado da placa A).
const double espessuraCorreiaX = 1.2;
var garraBelt = blocoFixacaoBeltPeca.Garra;
Point3D NoPlanoCorreiaX(Point3D p) => new Point3D(p.X, p.Y, zCentroCorreiaX);
Point3D NaGarraBelt(double x, double y) => NoPlanoCorreiaX(blocoFixacaoBelt.ToWorld(blocoFixacaoBeltPeca.PosicaoGarra.Apply(new Point3D(x, y, 0))));
// Raios da linha de centro: o de cada peça mais meia espessura da correia.
var raioCorreiaNarizGarra = garraBelt.RaioNariz + espessuraCorreiaX / 2;
var raioCorreiaParafusoGarra = garraBelt.RaioParafuso + espessuraCorreiaX / 2;
var raioCorreiaF623 = rolamentoF623Peca.DiametroExterno / 2 + espessuraCorreiaX / 2;
var raioCorreiaF686 = rolamentoF686Peca.DiametroExterno / 2 + espessuraCorreiaX / 2;
var raioCorreiaPoliaX = poliaXPeca.DiametroExterno / 2 + espessuraCorreiaX / 2;
// Pontas na boca do canal, na camada de cima (encostada no teto do canal, tangente ao nariz).
var pontaCorreiaXA = NaGarraBelt(garraBelt.Comprimento / 2, garraBelt.NarizY - raioCorreiaNarizGarra);
var pontaCorreiaXB = NaGarraBelt(-garraBelt.Comprimento / 2, garraBelt.NarizY - raioCorreiaNarizGarra);
var caminhoCorreiaX = SweepPath.AroundCircles(pontaCorreiaXA, new[] { new SweepWrap(NaGarraBelt(-garraBelt.NarizX, garraBelt.NarizY), raioCorreiaNarizGarra, Clockwise: true), new SweepWrap(NaGarraBelt(garraBelt.DistanciaParafuso, garraBelt.ParafusoY), raioCorreiaParafusoGarra, Clockwise: false), new SweepWrap(NoPlanoCorreiaX(eixoRolamentosPlacaA), raioCorreiaF623, Clockwise: false), new SweepWrap(NoPlanoCorreiaX(centroEspacadorMotor2), raioCorreiaF686, Clockwise: true), new SweepWrap(NoPlanoCorreiaX(poliaX.ToWorld(Point3D.Origin)), raioCorreiaPoliaX, Clockwise: false), new SweepWrap(NoPlanoCorreiaX(centroEspacadorMotor1), raioCorreiaF686, Clockwise: true), new SweepWrap(NoPlanoCorreiaX(eixoRolamentosPlacaB), raioCorreiaF623, Clockwise: false), new SweepWrap(NaGarraBelt(-garraBelt.DistanciaParafuso, garraBelt.ParafusoY), raioCorreiaParafusoGarra, Clockwise: false), new SweepWrap(NaGarraBelt(garraBelt.NarizX, garraBelt.NarizY), raioCorreiaNarizGarra, Clockwise: true), }, pontaCorreiaXB, Vector3D.UnitZ);
var correiaGt2X = new SweepFeature(SweepSection.Rectangle(espessuraCorreiaX, larguraCorreiaX), caminhoCorreiaX, upReference: Vector3D.UnitZ)
{
    Name = "correia_gt2_x",
    Color = "#303030"
};
AddFeature(correiaGt2X);
// --- Chapa de 20 x 10 mm (arestas chanfradas) assentada no topo do bloco_fixacao_belt ---
// Reproduz, na mesma posição, os dois furos verticais de 3,2 mm do bloco (furo_vertical_3_2 e
// o seu espelhado, distantes 11 mm). As posições são obtidas convertendo as coordenadas locais
// desses furos para o mundo, então a chapa acompanha o bloco mesmo se ele for girado/movido.
var chapaFurosBeltPeca = new ChapaFurosBelt();
var xPlanoEspelhoBelt = blocoFixacaoBeltPeca.BaseCorpoX + blocoFixacaoBeltPeca.LarguraCorpoX;
var furoVerticalBeltA = blocoFixacaoBelt.ToWorld(new Point3D(blocoFixacaoBeltPeca.FuroVerticalX, blocoFixacaoBeltPeca.FuroVerticalY, 0));
var furoVerticalBeltB = blocoFixacaoBelt.ToWorld(new Point3D(2.0 * xPlanoEspelhoBelt - blocoFixacaoBeltPeca.FuroVerticalX, blocoFixacaoBeltPeca.FuroVerticalY, 0));
var xChapaFurosBelt = (furoVerticalBeltA.X + furoVerticalBeltB.X) / 2.0 - chapaFurosBeltPeca.LarguraX / 2.0;
var yChapaFurosBelt = (furoVerticalBeltA.Y + furoVerticalBeltB.Y) / 2.0 - chapaFurosBeltPeca.ComprimentoY / 2.0;
var zChapaFurosBelt = zBaseTrilhoX + carrinhoXPeca.Altura + blocoFixacaoBeltPeca.AlturaCorpo;
var chapaFurosBelt = Add(chapaFurosBeltPeca, at: Placement.At(xChapaFurosBelt, yChapaFurosBelt, zChapaFurosBelt), name: "chapa_furos_belt", color: "#00CC6A");
// --- Tubo retangular 50 x 30 (parede 2, quinas R2) de aço, preso sob as extrusões Y ---
// O tubo real tem 280 mm e fica centrado entre as extrusões. Em Y a face de trás fica vaoCarrinhoZTubo à
// frente do topo do carrinho Z mais avançado (o B, 0,45 mm à frente do A), espaço para a fixação do
// carrinho no tubo, e o tubo avança 50 mm para +Y. Assim ele também passa longe do motor Z, que avança
// por baixo dele.
// Comprimento do tubo no Y local:
// girado −90° em Z, o Y local aponta para +X do mundo e o X local para −Y, por isso a origem fica
// no canto +Y.
// O tubo ficava sobre as extrusões, na altura do motor X, e limitava o curso Y para −Y. Agora fica sob
// elas, afastado por um espaçador impresso sob cada extrusão Y: o motor X (base 1 mm abaixo das
// extrusões) passa por cima do tubo. O fuso Z passa atrás do tubo (ver
// suporte_fuso_z, no fim do arquivo), então o tubo não tem mais o furo passante. Tem, sim, os dois furos M5
// que prendem o suporte_fuso_z em cima dele, atravessando as duas paredes: as medidas são as do suporte.
// (espacadorTuboTravessaPeca é declarada no topo, porque entra na referência de altura.)
var zTopoTuboTravessa = zBaseExtrusoesY - espacadorTuboTravessaPeca.Altura;
// Em X passa um pouco além da face externa de cada extrusão Y. Os furos que prendem o tubo nas extrusões
// ainda vão ser refeitos e não estão modelados. A fixação do carrinho Z no tubo (no vão de
// vaoCarrinhoZTubo) ainda não está modelada.
// Girado −90° em Z, a face x = Largura do tubo é a traseira (−Y do mundo), a do lado do fuso.
var tuboTravessaPeca = new TuboRetangular(Comprimento: 280, Largura: espacadorTuboTravessaPeca.Profundidade, Altura: 30, DiametroFurosPar: SuporteFusoZ.DiametroFurosTubo, DistanciaFurosPar: SuporteFusoZ.DistanciaFurosTubo, RecuoFurosPar: SuporteFusoZ.RecuoFurosTubo);
var xCentroGantry = (cantoExtrusaoYA.X + cantoExtrusaoYB.X) / 2;
const double vaoCarrinhoZTubo = 12;
var yTopoCarrinhosZ = Math.Max(carrinhoZA.ToWorld(new Point3D(0, 0, carrinhoZPeca.Altura)).Y, carrinhoZB.ToWorld(new Point3D(0, 0, carrinhoZPeca.Altura)).Y);
var yFaceTrasTuboTravessa = yTopoCarrinhosZ + vaoCarrinhoZTubo;
var tuboTravessa = Add(tuboTravessaPeca, at: Placement.At(xCentroGantry - tuboTravessaPeca.Comprimento / 2, yFaceTrasTuboTravessa + tuboTravessaPeca.Largura, zTopoTuboTravessa - tuboTravessaPeca.Altura, rotationZDegrees: -90), name: "tubo_travessa");
// Um espaçador sob cada extrusão Y, na mesma faixa em Y do tubo.
var espacadorTuboTravessaA = Add(espacadorTuboTravessaPeca, at: Placement.At(cantoExtrusaoYA.X, yFaceTrasTuboTravessa, zTopoTuboTravessa), name: "espacador_tubo_travessa_a", color: "#00CC6A");
var espacadorTuboTravessaB = Add(espacadorTuboTravessaPeca, at: Placement.At(cantoExtrusaoYB.X - espacadorTuboTravessaPeca.Largura, yFaceTrasTuboTravessa, zTopoTuboTravessa), name: "espacador_tubo_travessa_b", color: "#00CC6A");
// --- Suporte em U impresso que prende cada carrinho Z no tubo travessa ---
// Em pé, com o Z da peça para cima como foi desenhada, só girada 90° em torno de Z: a face de trás da
// parede de fundo encosta no topo do carrinho (voltado para +Y) e o vão do U abre para o tubo. Os 4 M4
// atravessam o fundo e casam com a malha 26 × 26 do carrinho: a origem da peça (centro em Y e em Z) vai
// no centro da malha, sobre o topo do carrinho. A e B são iguais (a peça é simétrica no Y local).
// A base do U apoia no topo do tubo: é isso que dá a altura do carrinho Z (suporteUCarrinhoZPeca é declarada
// no topo, na referência de altura).
var centroTopoCarrinhoZA = carrinhoZA.ToWorld(new Point3D(carrinhoZPeca.Largura / 2, carrinhoZPeca.Comprimento / 2, carrinhoZPeca.Altura));
var centroTopoCarrinhoZB = carrinhoZB.ToWorld(new Point3D(carrinhoZPeca.Largura / 2, carrinhoZPeca.Comprimento / 2, carrinhoZPeca.Altura));
var girarSuporteUCarrinhoZ = Placement.Rotation(Vector3D.UnitZ, 90);
var suporteUCarrinhoZA = Add(suporteUCarrinhoZPeca, at: girarSuporteUCarrinhoZ.Then(Placement.Translate(new Vector3D(centroTopoCarrinhoZA.X, centroTopoCarrinhoZA.Y + suporteUCarrinhoZPeca.EspessuraFundo, centroTopoCarrinhoZA.Z))), name: "suporte_u_carrinho_z_a", color: "#00CC6A");
var suporteUCarrinhoZB = Add(suporteUCarrinhoZPeca, at: girarSuporteUCarrinhoZ.Then(Placement.Translate(new Vector3D(centroTopoCarrinhoZB.X, centroTopoCarrinhoZB.Y + suporteUCarrinhoZPeca.EspessuraFundo, centroTopoCarrinhoZB.Z))), name: "suporte_u_carrinho_z_b", color: "#00CC6A");
// --- Motores NEMA17 do eixo Y (movem carrinhoYA e carrinhoYB), de ponta-cabeça ao lado de cada extrusão Y ---
// Cada motor fica no vão entre a extrusão Y e a estrutura, com o eixo para baixo, encostado (com folga) na
// face externa da extrusão Y. A polia, no
// eixo, cai na faixa de altura da garra da correia (bloco_ficacao_belt_vao_correia), e a correia corre em
// Y, de pé (eixo da polia vertical).
// Ficam junto à ponta traseira (−Y) das extrusões Y, como antes, mas de ponta-cabeça: o eixo aponta para
// baixo e a polia fica embaixo do motor. A polia continua na mesma faixa de altura de quando o motor
// estava em pé (logo acima do tubo travessa), alinhada com a garra da correia; o corpo do motor sobe
// acima dela. Atrás da ponta das extrusões Y, a polia fica fora do alcance da garra, que não passaria
// por ela: o curso para −Y continua limitado pelo motor X (139,3 mm).
// Todas as folgas em X e Y são folgaMotorY. Ainda falta o suporte que prende cada motor ao gantry.
const double folgaMotorY = 1;
const double folgaPoliaBossMotorY = 1;
var poliaYPeca = new PoliaGt2(Dentes: 24, Altura: 20, AlturaCubo: 7);
var meioLadoMotorY = motorNema17Peca.Lado / 2;
// Elevação do conjunto do motor Y (motor e polia): quem levanta é a TravaSuporteMotorY, que ganhou uma sola de
// Elevacao milímetros — ela assenta no topo do pedestal e o suporte passa a apoiar sobre essa sola. O suporte é
// reaproveitado como está (já impresso, espessura de 10) e o pedestal fica com a altura de antes: o AlturaApoio
// dele desconta esta elevação.
const double elevacaoMotoresY = 5;
// Faixa da polia: a mesma de quando o motor ficava em pé com a base folgaMotorY acima do tubo travessa,
// deslocada elevacaoMotoresY para cima com o motor (a polia está no eixo dele).
var zBaixoPoliaY = zTopoTuboTravessa + folgaMotorY + motorNema17Peca.Comprimento + motorNema17Peca.AlturaBoss + folgaPoliaBossMotorY + elevacaoMotoresY;
// Distância, no eixo do motor, da base traseira do corpo até a face do cubo da polia.
var alturaBasePoliaYNoMotor = motorNema17Peca.Comprimento + motorNema17Peca.AlturaBoss + folgaPoliaBossMotorY;
// De ponta-cabeça: a base traseira do corpo (origem local) fica em cima, a face do cubo da polia embaixo dela.
var zBaseMotoresY = zBaixoPoliaY + poliaYPeca.Altura + alturaBasePoliaYNoMotor;
var inverterMotorY = Placement.Rotation(Vector3D.UnitX, 180);
// Em X os motores ficam aproximacaoMotorYExtrusao mais perto da extrusão Y do que a folga folgaMotorY daria.
const double aproximacaoMotorYExtrusao = 5;
// Referência em Y da face da frente de cada motor: onde ficava a face de trás do trilho Z, quando ele era
// preso nas verticais externas (RecuoTrilho à frente do canto de referência).
var yFundoTrilhoZA = cantoExtrusaoYA.Y + carrinhoZPeca.RecuoTrilho;
var yFundoTrilhoZB = cantoExtrusaoYB.Y + carrinhoZPeca.RecuoTrilho;
var motorYA = Add(motorNema17Peca, at: inverterMotorY.Then(Placement.At(cantoExtrusaoYA.X - folgaMotorY - meioLadoMotorY + aproximacaoMotorYExtrusao, yFundoTrilhoZA - folgaMotorY - meioLadoMotorY, zBaseMotoresY)), name: "motor_nema17_y_a");
var motorYB = Add(motorNema17Peca, at: inverterMotorY.Then(Placement.At(cantoExtrusaoYB.X + folgaMotorY + meioLadoMotorY - aproximacaoMotorYExtrusao, yFundoTrilhoZB - folgaMotorY - meioLadoMotorY, zBaseMotoresY)), name: "motor_nema17_y_b");
// Um suporte_motor_nema17 em cada motor Y, invertido junto com ele: a face de baixo da placa encosta na
// face frontal do motor (agora voltada para baixo) e a placa desce dela; o eixo e a polia passam pelo furo
// de alívio. A face da frente do suporte (a das fixações laterais com porca M3) fica voltada para a
// extrusão Y ao lado, girando −90° (A, extrusão em +X) ou +90° (B, extrusão em −X) em Z depois de
// inverter. A fixação do suporte no gantry ainda vai ser feita com outras peças.
var faceFrontalMotorYNoMotor = new Point3D(0, 0, motorNema17Peca.Comprimento);
var suporteMotorYA = Add(suporteMotorNema17Peca, at: inverterMotorY.Then(Placement.At(motorYA.ToWorld(faceFrontalMotorYNoMotor), rotationZDegrees: -90)), name: "suporte_motor_nema17_y_a", color: "#00CC6A");
var suporteMotorYB = Add(suporteMotorNema17Peca, at: inverterMotorY.Then(Placement.At(motorYB.ToWorld(faceFrontalMotorYNoMotor), rotationZDegrees: 90)), name: "suporte_motor_nema17_y_b", color: "#00CC6A");
// Cada suporte de motor Y vai na extrusão Y por duas peças, no fim dela onde o trilho já acabou, todas as
// fixações na estrutura em Z: o pedestal_motor_y_2020 assenta no topo da extrusão (2 M3 de cima no canal) e
// sustenta a trava; a trava_suporte_motor_y encosta na face da frente do suporte (2 M3 em X nas porcas
// laterais dele, apertados na bancada), tem uma sola de Elevacao onde o suporte apoia e é presa no topo do
// pedestal por 2 M3 verticais. As duas têm o comprimento do suporte em Y. AlturaApoio, AvancoSuporte e a
// elevação saem da posição do suporte: a face de cima dele (de ponta-cabeça, a de encosto no motor fica em
// cima) menos a espessura, menos a sola da trava, e quanto a face da frente passa da face de fora da extrusão.
// As do B são as mesmas peças giradas 180°.
var zTopoExtrusoesY = zBaseExtrusoesY + extrusaoSobTrilhoYPeca.Altura;
var faceFrenteSuporteMotorYA = suporteMotorYA.ToWorld(new Point3D(0, -suporteMotorNema17Peca.ComprimentoFrente, suporteMotorNema17Peca.Espessura));
// Altura do pedestal: da face de baixo do suporte até o topo da extrusão, descontada a elevação que a trava
// acrescenta (o suporte fica elevacaoMotoresY acima do topo do pedestal, apoiado na sola da trava).
var alturaApoioMotorY = faceFrenteSuporteMotorYA.Z - zTopoExtrusoesY - elevacaoMotoresY;
var avancoSuporteMotorY = faceFrenteSuporteMotorYA.X - cantoExtrusaoYA.X;
var pedestalMotorYPeca = new PedestalMotorY2020(AlturaApoio: alturaApoioMotorY, AvancoSuporte: avancoSuporteMotorY, Comprimento: suporteMotorNema17Peca.Largura);
var travaSuporteMotorYPeca = new TravaSuporteMotorY(AvancoSuporte: avancoSuporteMotorY, Espessura: suporteMotorNema17Peca.Espessura, Elevacao: elevacaoMotoresY, Comprimento: suporteMotorNema17Peca.Largura);
var xCentroExtrusaoYA = cantoExtrusaoYA.X + extrusaoSobTrilhoYPeca.Largura / 2;
var xCentroExtrusaoYB = cantoExtrusaoYB.X - extrusaoSobTrilhoYPeca.Largura / 2;
var yEixoMotorYA = motorYA.ToWorld(new Point3D(0, 0, 0)).Y;
var yEixoMotorYB = motorYB.ToWorld(new Point3D(0, 0, 0)).Y;
var pedestalMotorYA = Add(pedestalMotorYPeca, at: Placement.At(xCentroExtrusaoYA, yEixoMotorYA, zTopoExtrusoesY), name: "pedestal_motor_y_2020_a", color: "#00CC6A");
var pedestalMotorYB = Add(pedestalMotorYPeca, at: Placement.At(xCentroExtrusaoYB, yEixoMotorYB, zTopoExtrusoesY, rotationZDegrees: 180), name: "pedestal_motor_y_2020_b", color: "#00CC6A");
var travaSuporteMotorYA = Add(travaSuporteMotorYPeca, at: Placement.At(xCentroExtrusaoYA, yEixoMotorYA, zTopoExtrusoesY + alturaApoioMotorY), name: "trava_suporte_motor_y_a", color: "#00CC6A");
var travaSuporteMotorYB = Add(travaSuporteMotorYPeca, at: Placement.At(xCentroExtrusaoYB, yEixoMotorYB, zTopoExtrusoesY + alturaApoioMotorY, rotationZDegrees: 180), name: "trava_suporte_motor_y_b", color: "#00CC6A");
// --- Polias GT2 de 24 dentes do eixo Y: 20 mm, com cubo de 7 mm voltado para o motor (correia de 10 mm) ---
// No eixo de cada motor, folgaPoliaBossMotorY abaixo do boss, também de ponta-cabeça (cubo para cima).
var basePoliaYNoMotor = new Point3D(0, 0, alturaBasePoliaYNoMotor);
var poliaYA = Add(poliaYPeca, at: inverterMotorY.Then(Placement.At(motorYA.ToWorld(basePoliaYNoMotor))), name: "polia_gt2_y_a");
var poliaYB = Add(poliaYPeca, at: inverterMotorY.Then(Placement.At(motorYB.ToWorld(basePoliaYNoMotor))), name: "polia_gt2_y_b");
// --- Retorno da correia Y, na ponta +Y de cada extrusão Y ---
// A correia de 10 mm sai da polia, entra numa ponta da garra do bloco_ficacao_belt_vao_correia, sai pela
// outra, dá a volta nos rolamentos de retorno e volta pela polia, passando por fora da garra. Os rolamentos
// ficam num suporte_rolamentos_correia_y (o C do eixo X com as medidas da polia larga), preso pelo rasgo da parede de um
// suporte_retorno_correia_y, que é a mesma conexão da parede do bloco.
//  - Três 623 empilhados, F623 embaixo e em cima com as flanges para fora e um 623 sem flange no meio:
//    10 mm entre flanges, como os dois F623 do eixo X dão os 6 mm daquela correia.
//  - Altura: centrados na faixa dos dentes da polia Y. A garra é aberta em cima e a correia corre na faixa
//    da polia, que tem flanges.
//  - Em X: no meio entre a linha do canal da garra (onde a correia entra, encostada na parede da garra) e o
//    ramo de retorno que sai da polia por fora. Os dois ramos ficam a menos de 1,1 mm dessas linhas.
//  - Em Y: a haste do C encosta na parede do suporte_retorno_correia_y, que fica rente à ponta da extrusão.
//    O carrinho Y para antes de chegar aos braços do C, então o curso útil é menor que o do trilho.
const double espessuraCorreiaY = 1.2;
var rolamento623Peca = new Rolamento(); // 623ZZ: 3 × 10 × 4, sem flange
var alturaRolamentosRetornoY = rolamentoF623Peca.Largura + rolamento623Peca.Largura + rolamentoF623Peca.Largura;
var zCentroCorreiaY = poliaYA.ToWorld(new Point3D(0, 0, poliaYPeca.AlturaCubo + poliaYPeca.EspessuraFlange + poliaYPeca.LarguraDentes / 2)).Z;
var zBaseRolamentosRetornoY = zCentroCorreiaY - alturaRolamentosRetornoY / 2;
// O C do Y tem peça própria, com as medidas fixas no arquivo dela: as duas pontas usam a mesma peça, sem
// nada mudado aqui.
var suporteRolamentosYPeca = new SuporteRolamentosCorreiaY();
var raioCorreiaPoliaY = poliaYPeca.DiametroExterno / 2 + espessuraCorreiaY / 2;
var garraCorreiaY = blocoFicacaoBeltVaoCorreiaPeca.Garra;
// Linha do canal: a camada da correia que entra, encostada na parede do canal (y local = YParede da garra).
var xCanalGarraA = blocoFicacaoBeltVaoCorreiaA.ToWorld(new Point3D(0, garraCorreiaY.YParede + espessuraCorreiaY / 2, 0)).X;
var xCanalGarraB = blocoFicacaoBeltVaoCorreiaB.ToWorld(new Point3D(0, garraCorreiaY.YParede + espessuraCorreiaY / 2, 0)).X;
// Ramo de retorno: sai da polia pelo lado de fora (−X na A, +X na B).
var xRetornoPoliaA = poliaYA.ToWorld(Point3D.Origin).X - raioCorreiaPoliaY;
var xRetornoPoliaB = poliaYB.ToWorld(Point3D.Origin).X + raioCorreiaPoliaY;
// O suporte na extrusão: origem na aresta de baixo da face externa, na ponta +Y. A base fica ao lado da
// extrusão, com a altura dela, e a parede sobe rente à ponta; a face de apoio da parede é o plano da haste
// do C. As medidas (altura da parede, rasgo) são fixas no arquivo da peça.
var pontaExtrusaoYA = extrusaoSobTrilhoYA.ToWorld(new Point3D(0, extrusaoSobTrilhoYPeca.Comprimento, 0));
var pontaExtrusaoYB = extrusaoSobTrilhoYB.ToWorld(new Point3D(extrusaoSobTrilhoYPeca.Largura, extrusaoSobTrilhoYPeca.Comprimento, 0));
var suporteRetornoCorreiaYPeca = new SuporteRetornoCorreiaY();
var eixoRetornoYA = new Point3D((xCanalGarraA + xRetornoPoliaA) / 2, pontaExtrusaoYA.Y - suporteRetornoCorreiaYPeca.EspessuraParede - suporteRolamentosYPeca.DistanciaEixo, zBaseRolamentosRetornoY);
var eixoRetornoYB = new Point3D((xCanalGarraB + xRetornoPoliaB) / 2, pontaExtrusaoYB.Y - suporteRetornoCorreiaYPeca.EspessuraParede - suporteRolamentosYPeca.DistanciaEixo, zBaseRolamentosRetornoY);
// O C abre para −Y (os dois ramos saem por ali) e a haste vai para +Y até a parede: girado −90° em Z, o
// +X local (da parede para o eixo) aponta para −Y. É simétrico no Y local, então A e B são iguais.
var suporteRolamentosYA = Add(suporteRolamentosYPeca, at: Placement.At(eixoRetornoYA.X, eixoRetornoYA.Y + suporteRolamentosYPeca.DistanciaEixo, eixoRetornoYA.Z, rotationZDegrees: -90), name: "suporte_rolamentos_correia_y_a", color: "#00CC6A");
var suporteRolamentosYB = Add(suporteRolamentosYPeca, at: Placement.At(eixoRetornoYB.X, eixoRetornoYB.Y + suporteRolamentosYPeca.DistanciaEixo, eixoRetornoYB.Z, rotationZDegrees: -90), name: "suporte_rolamentos_correia_y_b", color: "#00CC6A");
var rolamentoRetornoYAInferior = Add(rolamentoF623Peca, at: Placement.At(eixoRetornoYA), name: "rolamento_f623_retorno_y_a_inferior");
var rolamentoRetornoYAMeio = Add(rolamento623Peca, at: Placement.At(eixoRetornoYA.X, eixoRetornoYA.Y, eixoRetornoYA.Z + rolamentoF623Peca.Largura), name: "rolamento_623_retorno_y_a_meio");
var rolamentoRetornoYASuperior = Add(rolamentoF623Peca with { FlangeNoTopo = true }, at: Placement.At(eixoRetornoYA.X, eixoRetornoYA.Y, eixoRetornoYA.Z + rolamentoF623Peca.Largura + rolamento623Peca.Largura), name: "rolamento_f623_retorno_y_a_superior");
var rolamentoRetornoYBInferior = Add(rolamentoF623Peca, at: Placement.At(eixoRetornoYB), name: "rolamento_f623_retorno_y_b_inferior");
var rolamentoRetornoYBMeio = Add(rolamento623Peca, at: Placement.At(eixoRetornoYB.X, eixoRetornoYB.Y, eixoRetornoYB.Z + rolamentoF623Peca.Largura), name: "rolamento_623_retorno_y_b_meio");
var rolamentoRetornoYBSuperior = Add(rolamentoF623Peca with { FlangeNoTopo = true }, at: Placement.At(eixoRetornoYB.X, eixoRetornoYB.Y, eixoRetornoYB.Z + rolamentoF623Peca.Largura + rolamento623Peca.Largura), name: "rolamento_f623_retorno_y_b_superior");
// O B é a imagem do A pelo plano X = 0.
var suporteRetornoCorreiaYPecaB = new SuporteRetornoCorreiaY(Espelhado: true);
var suporteRetornoCorreiaYA = Add(suporteRetornoCorreiaYPeca, at: Placement.At(pontaExtrusaoYA), name: "suporte_retorno_correia_y_a", color: "#00CC6A");
var suporteRetornoCorreiaYB = Add(suporteRetornoCorreiaYPecaB, at: Placement.At(pontaExtrusaoYB), name: "suporte_retorno_correia_y_b", color: "#00CC6A");
// --- Eixo Z: motor NEMA17 no chão, fuso T8 atrás do tubo travessa e porca no suporte_fuso_z ---
// O motor fica na estrutura fixa, em pé (eixo em +Z), com a base no chão: a face de baixo das extrusões
// da base (extrusao_2020_base_y_*), uma altura de perfil abaixo da ponta de baixo das
// verticais (a base do lado A está 0,45 mm acima da do B; vale a do B). O acoplamento liga o eixo do
// motor ao fuso; a porca, parafusada em cima da chapa do suporte_fuso_z, leva o gantry (preso aos
// carrinhos Z) quando o fuso gira.
// O eixo fica atrás do tubo (−Y), no meio dele em X, preso à estrutura, à distância da face traseira do tubo
// que o suporte_fuso_z pede (SuporteFusoZ.DistanciaFusoFurosTubo até os furos M5). O suporte é parafusado em cima do tubo e
// carrega todo o gantry; soltar os dois parafusos dele desacopla o eixo Z, o que facilita a desmontagem.
var zPontaBaixoExtrusoesZ = extrusaoTrilhoZA.ToWorld(new Point3D(0, 0, 0)).Z;
// Pela referência de altura (topo do arquivo), zChao dá 0. Ele continua medido da geometria, e não
// fixo em 0, para o motor e a mesa ficarem certos mesmo que a soma do topo saia de sincronia.
var zChao = zPontaBaixoExtrusoesZ - extrusaoTrilhoZPeca.Altura;
// A face traseira do tubo é o x local = Largura (girado −90° em Z, o X local aponta para −Y do mundo).
// O suporte é uma chapa apoiada no topo do tubo, que avança para trás dele até o eixo (DistanciaEixoTubo, que
// sai da peça: o eixo é posicionado a partir do tubo, e o motor, o acoplamento e o fuso vão junto).
// Dois M5 de cabeça cilíndrica descem pela chapa e pelas duas paredes do tubo, nos furos do tubo (centrados no
// fuso em X, a SuporteFusoZ.RecuoFurosTubo da face traseira), com a cabeça em cima da chapa e a porca por
// baixo do tubo.
// Com o bico na mesa (posicaoGantryZ) a face de baixo da chapa fica 12 mm acima do topo do acoplamento.
var centroTopoTraseiroTubo = tuboTravessa.ToWorld(new Point3D(tuboTravessaPeca.Largura, tuboTravessaPeca.Comprimento / 2, tuboTravessaPeca.Altura));
var suporteFusoZPeca = new SuporteFusoZ();
var yEixoFusoZ = centroTopoTraseiroTubo.Y - suporteFusoZPeca.DistanciaEixoTubo;
var eixoFusoZ = new Point3D(centroTopoTraseiroTubo.X, yEixoFusoZ, centroTopoTraseiroTubo.Z + suporteFusoZPeca.Espessura);
var suporteFusoZ = Add(suporteFusoZPeca, at: Placement.At(eixoFusoZ), name: "suporte_fuso_z", color: "#00CC6A");
var motorZ = Add(motorNema17Peca, at: Placement.At(eixoFusoZ.X, eixoFusoZ.Y, zChao), name: "motor_nema17_z");
// O eixo do motor entra insercaoEixoAcoplamentoZ no furo de baixo do acoplamento (que tem metade
// do comprimento, 12,5 mm): a ponta do eixo para 0,5 mm antes do fuso.
const double insercaoEixoAcoplamentoZ = 12;
var acoplamentoZPeca = new AcoplamentoFlexivel();
var zPontaEixoMotorZ = motorZ.ToWorld(new Point3D(0, 0, motorNema17Peca.Comprimento + motorNema17Peca.AlturaBoss + motorNema17Peca.ComprimentoEixo)).Z;
var zBaseAcoplamentoZ = zPontaEixoMotorZ - insercaoEixoAcoplamentoZ;
var acoplamentoZ = Add(acoplamentoZPeca, at: Placement.At(eixoFusoZ.X, eixoFusoZ.Y, zBaseAcoplamentoZ), name: "acoplamento_z");
// O fuso começa no meio do acoplamento e vai até folgaFusoAcimaPorcaZ acima do topo da porca com o gantry no
// topo do curso. O trilho é centrado no carrinho com o gantry no meio do curso, então o curso para cada
// lado é a sobra do trilho dividida por dois, contado da base do tubo nesse meio do curso (o fuso é fixo
// e não acompanha posicaoGantryZ); o fuso sobe por trás do tubo, pela passagem da chapa.
const double folgaFusoAcimaPorcaZ = 10;
var cursoGantryZ = (trilhoZPeca.Comprimento - carrinhoZPeca.Comprimento) / 2;
var zBaseFusoZ = zBaseAcoplamentoZ + acoplamentoZPeca.Comprimento / 2;
var porcaFusoZPeca = new PorcaFlangeadaT8();
var zTopoFusoZ = NoMeioDoCursoZ(suporteFusoZ.ToWorld(Point3D.Origin)).Z + porcaFusoZPeca.Comprimento + cursoGantryZ + folgaFusoAcimaPorcaZ;
var fusoZ = Add(new FusoTrapezoidal(Comprimento: zTopoFusoZ - zBaseFusoZ), at: Placement.At(eixoFusoZ.X, eixoFusoZ.Y, zBaseFusoZ), name: "fuso_z");
// Porca com o flange assentado em cima da chapa do suporte e o corpo para cima (a orientação da peça). Os
// furos do flange ficam nos eixos X e Y, os mesmos do suporte.
var porcaFusoZ = Add(porcaFusoZPeca, at: Placement.At(eixoFusoZ), name: "porca_fuso_z");
// --- Mesa de impressão (200 x 300), fixa na estrutura ---
// Topo a alturaMesaAcimaDoChao do ponto mais baixo da base (zChao), como na máquina hoje. Centrada no
// bico com os carrinhos X e Y no meio do curso (é a posição em que eles estão na cena). Os apoios da
// mesa ainda não estão modelados.
const double larguraMesa = 200; // X
const double profundidadeMesa = 300; // Y
const double espessuraMesa = 3;
const double alturaMesaAcimaDoChao = 60;
var centroBico = hotend.ToWorld(Point3D.Origin);
var zTopoMesa = zChao + alturaMesaAcimaDoChao;
var mesa = new BoxFeature(new Point3D(centroBico.X - larguraMesa / 2, centroBico.Y - profundidadeMesa / 2, zTopoMesa - espessuraMesa), larguraMesa, profundidadeMesa, espessuraMesa)
{
    Name = "mesa",
    Color = "#B0B0B0"
};
AddFeature(mesa);
// --- Chapa de MDF que segura a mesa, aparafusada no topo das duas extrusões da base ---
// Em X vai da face externa da base A à da base B; em Y cobre a projeção da mesa, mas para na travessa X
// da frente, que apoia nas mesmas extrusões. Apoia na mais alta das duas: a base A fica 0,45 mm acima da
// B (ver pivoExtrusoesDeitadas). O vão entre a chapa e a mesa (apoios, molas) ainda não está modelado.
const double espessuraChapaMdf = 12;
var xFaceExternaBaseA = extrusao_2020_base_y_a.ToWorld(Point3D.Origin).X;
var xFaceExternaBaseB = extrusao_2020_base_y_b.ToWorld(new Point3D(extrusaoBaseYPeca.Largura, 0, 0)).X;
var yInicioChapaMdf = centroBico.Y - profundidadeMesa / 2;
var yFimChapaMdf = Math.Min(centroBico.Y + profundidadeMesa / 2, yFaceTrasFrontais - extrusaoTravessaXPeca.Largura);
var chapa_mdf_mesa = new BoxFeature(new Point3D(xFaceExternaBaseA, yInicioChapaMdf, zTopoBase), xFaceExternaBaseB - xFaceExternaBaseA, yFimChapaMdf - yInicioChapaMdf, espessuraChapaMdf)
{
    Name = "chapa_mdf_mesa",
    Color = "#A67B50"
};
AddFeature(chapa_mdf_mesa);
// --- Espaçador: bloco 6 x 20 x 20 com duas abas de 3 mm nas bordas da face −X e furo central em X ---
// A face +X fica encostada na extrusao_2020_trilho_z_b (X = 180,11); o espaçador cresce dela para −X.
var espacadorPeca = new Espacador();
var espacador = Add(espacadorPeca, at: Placement.At(180.11328 - espacadorPeca.EspessuraAba - espacadorPeca.Espessura, -205.5, 20), name: "espacador");
// --- Bloco de fixação 30 x 20 x 20 com três furos passantes para M4 (dois em Z, um em Y) ---
var bloco_fixacao_m4 = Add(new BlocoFixacaoM4(), at: Placement.At(65.1118, -265.5, 40), name: "bloco_fixacao_m4");
// --- Bloco de fixação da ponta 30 x 20 x 20 para M3 com rebaixo de 3 mm nas duas bocas: dois furos em Z num lado, o furo em Y no outro ---
var bloco_fixacao_ponta_m3 = Add(new BlocoFixacaoPontaM3(), at: Placement.At(165.1118, -265.5, 40), name: "bloco_fixacao_ponta_m3");
// --- Chapa que emenda a extrusão do topo B na vertical traseira B, pela face externa (+X) das duas ---
// A chapa é desenhada deitada (furos em Z). O giro de +90° em Y põe o Z local (espessura) em +X, para fora dos
// perfis, e o X local (comprimento) em −Z, descendo do topo. A origem dela vai para a face externa da vertical,
// rente à face de trás (o z local da vertical deitada vai para −Y, então z = Altura é a face −Y), no topo da
// extrusão do topo, que fica uma altura de perfil acima da vertical.
var deitarChapaEmenda = Placement.Rotation(Vector3D.UnitY, 90);
var topoChapaEmendaTopoTraseiraB = extrusao_2020_trilho_z_b_traseira.ToWorld(new Point3D(extrusaoTrilhoZPeca.Largura, extrusaoTrilhoZPeca.Comprimento + extrusaoBaseYPeca.Altura, extrusaoTrilhoZPeca.Altura));
var chapa_emenda_topo_traseira_b = Add(new ChapaEmendaTopoTraseira(), at: deitarChapaEmenda.Then(Placement.At(topoChapaEmendaTopoTraseiraB)), name: "chapa_emenda_topo_traseira_b", color: "#00CC6A");
// --- Endstop Z: BlocoFixacaoLosangoM3 + BracoFixacaoM3 + AdaptadorEndstop na extrusao_2020_trilho_z_b_frontal ---
// O mesmo conjunto da cena Teste2: o bloco encosta numa face da vertical, com os furos de cima e de baixo no canal
// dela (porcas T); o braço sai do bloco, preso pelos dois parafusos da meia altura; o AdaptadorEndstop deita no
// topo do braço, preso pelo parafuso vertical do braço; o endstop fica na placa do adaptador, alavanca para cima.
// As posições do braço, do adaptador e do endstop são as da Teste2, medidas no referencial do bloco
// (montagemEndstopZ). Aqui o bloco vai na face interna (−X) da vertical, girado 180° em Z: o braço aponta para o
// gantry (−X) e o endstop fica virado para −Y, para o fundo da máquina.
// Altura: a alavanca encostada no microswitch (5,5 acima da origem do endstop) fica na altura do fundo das
// extrusões Y do gantry com o bico na mesa (posicaoGantryZBicoNaMesa, o −109,3 do topo do arquivo). A estrutura é
// fixa: a altura sai do meio do curso, e não da posição atual do gantry.
const double posicaoGantryZBicoNaMesa = -109.3;
const double alavancaEndstopAcionada = 5.5;
var blocoEndstopZPeca = new BlocoFixacaoLosangoM3();
var bracoEndstopZPeca = new BracoFixacaoM3();
var adaptadorEndstopZPeca = new AdaptadorEndstop();
var zFundoGantryBicoNaMesa = NoMeioDoCursoZ(new Point3D(0, 0, zBaseExtrusoesY)).Z + posicaoGantryZBicoNaMesa;
// Do pé do bloco até a origem do endstop: braço centrado no bloco, adaptador em cima do braço, furos 4 abaixo do topo da placa.
var subidaEndstopNoBloco = (blocoEndstopZPeca.Altura - bracoEndstopZPeca.Altura) / 2 + bracoEndstopZPeca.Altura + adaptadorEndstopZPeca.Altura - 4;
// Origem do bloco: o canto da face interna da vertical do lado +Y (girado 180°, o Y local cresce para −Y), para o
// meio da largura do bloco cair no canal.
var cantoFaceInternaFrontalB = extrusao_2020_trilho_z_b_frontal.ToWorld(Point3D.Origin);
var montagemEndstopZ = Placement.At(cantoFaceInternaFrontalB.X, cantoFaceInternaFrontalB.Y, zFundoGantryBicoNaMesa - alavancaEndstopAcionada - subidaEndstopNoBloco, rotationZDegrees: 180);
var bloco_endstop_z = Add(blocoEndstopZPeca, at: montagemEndstopZ, name: "bloco_endstop_z", color: "#00CC6A");
var braco_endstop_z = Add(bracoEndstopZPeca, at: Placement.At(blocoEndstopZPeca.Espessura, 0, (blocoEndstopZPeca.Altura - bracoEndstopZPeca.Altura) / 2).Then(montagemEndstopZ), name: "braco_endstop_z", color: "#00CC6A");
var adaptador_endstop_z = Add(adaptadorEndstopZPeca, at: Placement.At(blocoEndstopZPeca.Espessura + bracoEndstopZPeca.Comprimento, 0, (blocoEndstopZPeca.Altura - bracoEndstopZPeca.Altura) / 2 + bracoEndstopZPeca.Altura, rotationZDegrees: 90).Then(montagemEndstopZ), name: "adaptador_endstop_z", color: "#00CC6A");
var endstop_z = Add(new EndstopMecanico(), at: Placement.At(adaptador_endstop_z.ToWorld(new Point3D(adaptadorEndstopZPeca.Profundidade + 3, adaptadorEndstopZPeca.Comprimento / 2, adaptadorEndstopZPeca.Altura - 4)), rotationZDegrees: 270), name: "endstop_z");
// --- Endstop no tubo travessa: AdaptadorEndstopExtrusao colado com fita dupla face no topo do tubo ---
// A chapa deita com a face de trás (X local = 0) no topo do tubo: o X local vai para +Z, o Y local (largura) para
// +X e o Z local (altura) para +Y, então o endstop fica virado para cima e a alavanca aponta para a frente (+Y).
// O alto da chapa (onde fica o endstop) fica rente à face da frente do tubo; os 43 de altura cabem nos 50 do tubo.
// Em X, à esquerda (−X) do suporte_fuso_z com 2 mm de folga: à direita o vão até o suporte_u_carrinho_z_b é menor
// que os 35 de largura. A perna da chapa fica do lado do suporte_fuso_z. Ele anda junto com o gantry.
var adaptadorEndstopTuboPeca = new AdaptadorEndstopExtrusao();
const double larguraAdaptadorEndstopTubo = 35;
var deitarAdaptadorEndstopTubo = Placement.Rotation(Vector3D.UnitY, -90).Then(Placement.Rotation(Vector3D.UnitZ, -90));
var yFaceFrenteTuboTravessa = tuboTravessa.ToWorld(Point3D.Origin).Y;
var xAdaptadorEndstopTubo = suporteFusoZ.ToWorld(Point3D.Origin).X - suporteFusoZPeca.Largura / 2 - 2 - larguraAdaptadorEndstopTubo;
var adaptador_endstop_tubo = Add(adaptadorEndstopTuboPeca, at: deitarAdaptadorEndstopTubo.Then(Placement.At(xAdaptadorEndstopTubo, yFaceFrenteTuboTravessa - adaptadorEndstopTuboPeca.Altura, zTopoTuboTravessa)), name: "adaptador_endstop_tubo", color: "#00CC6A");
var endstop_tubo = Add(new EndstopMecanico(), at: deitarAdaptadorEndstopTubo.Then(Placement.At(adaptador_endstop_tubo.ToWorld(new Point3D(adaptadorEndstopTuboPeca.Espessura + 8, 15, adaptadorEndstopTuboPeca.Altura - 4)))), name: "endstop_tubo");
// --- Endstop X: EndstopMecanico39x15 num AdaptadorEndstopX, embaixo da extrusao_2020_sob_trilho_y_b ---
// O X faz homing para +X depois do Y (que faz homing para −Y): o dissipador do hotend empurra a alavanca. O endstop fica
// na linha do eixo do hotend com o Y no home, deitado sobre a chapa, que é presa embaixo da extrusão Y B (fixa no gantry).
// Até onde o X vai: o suporte do hotend (e a conexão) bate no carrinho Y B quando a face +X dele chega na face −X do
// carrinho. Nada do adaptador nem da placa do endstop fica antes de onde o dissipador chega nesse batente (mais
// folgaDissipadorEndstopX): só a alavanca passa dali, então o clique vem pouco antes do batente.
// deslocamentoYHomeY: quanto o gantry X anda em Y, do lugar da cena até o home do Y. Estimado pelo choque do motor X com o
// adaptador_endstop_tubo (61,8 mm), menos o curso da alavanca; confira na máquina e ajuste.
const double deslocamentoYHomeY = -60;
const double folgaDissipadorEndstopX = 0.5;
var xFaceCarrinhoYB = carrinhoYB.ToWorld(Point3D.Origin).X;
var eixoHotend = hotend.ToWorld(Point3D.Origin);
var cursoMaxXHotend = xFaceCarrinhoYB - suporteHotendPeca.Largura / 2 - eixoHotend.X;
var xDissipadorNoBatente = eixoHotend.X + cursoMaxXHotend + hotendPeca.DiametroHeatsink / 2;
var xFaceInternaExtrusaoYB = extrusaoSobTrilhoYB.ToWorld(Point3D.Origin).X;
var endstopXPeca = new EndstopMecanico39x15();
var adaptadorEndstopXPeca = new AdaptadorEndstopX(XBordaPlaca: xDissipadorNoBatente + folgaDissipadorEndstopX - xFaceInternaExtrusaoYB,
    LarguraExtrusao: extrusaoSobTrilhoYPeca.Largura, YInicioEndstop: endstopXPeca.YInicio, YFimEndstop: endstopXPeca.YFim,
    DistanciaFurosEndstop: endstopXPeca.DistanciaFuros, DistanciaFurosBorda: endstopXPeca.DistanciaFurosBorda);
var adaptador_endstop_x = Add(adaptadorEndstopXPeca, at: Placement.At(xFaceInternaExtrusaoYB, eixoHotend.Y + deslocamentoYHomeY, zBaseExtrusoesY), name: "adaptador_endstop_x", color: "#00CC6A");
// A placa deita com os componentes para cima: o X local dela (espessura) vai para +Z e o Z local (borda da alavanca)
// para −X, para o hotend; o Y local (conector em −Y) fica em +Y.
var endstop_x = Add(endstopXPeca, at: Placement.Rotation(Vector3D.UnitY, -90).Then(Placement.At(adaptador_endstop_x.ToWorld(adaptadorEndstopXPeca.OrigemEndstop))), name: "endstop_x");
// --- Mostruário: uma cópia do probe (suporte, chapa e endstop), em pé no chão à frente da impressora ---
// Só para ver as peças: fica sempre visível, qualquer que seja usarProbe. Afastada 60 mm da face da frente das
// verticais frontais, com o clique a 10 mm do chão; girada como na máquina, os componentes do endstop ficam
// virados para quem olha de frente (+Y).
var yMostruarioProbe = yFaceTrasFrontais + extrusaoTrilhoZPeca.Largura + 60;
var montagemMostruarioProbe = Placement.At(0, yMostruarioProbe, zChao + 10 - chapaEndstopProbePeca.ZClique, rotationZDegrees: rotacaoExtrusoraZ);
var mostruario_suporte_probe = Add(suporteProbePeca, at: montagemMostruarioProbe, name: "mostruario_suporte_probe", color: "#00CC6A");
var mostruario_chapa_endstop_probe = Add(chapaEndstopProbePeca, at: Placement.At(0, -suporteProbePeca.EspessuraParede, 0).Then(montagemMostruarioProbe), name: "mostruario_chapa_endstop_probe", color: "#00CC6A");
var mostruario_endstop_probe = Add(endstopProbePeca, at: virarEndstopProbe.Then(Placement.At(mostruario_chapa_endstop_probe.ToWorld(chapaEndstopProbePeca.OrigemEndstop), rotationZDegrees: rotacaoExtrusoraZ)), name: "mostruario_endstop_probe");
// Peça de teste do passo dos furos do endstop, no chão ao lado do mostruário (+X).
var testeFurosEndstop = Add(new TesteFurosEndstop(DistanciaFuros: endstopProbePeca.DistanciaFuros), at: Placement.At(50, yMostruarioProbe, zChao), name: "teste_furos_endstop", color: "#00CC6A");
