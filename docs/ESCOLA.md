# Escola de Férias

## O cenário

`Assets/Ermo/Scenes/Escola.unity` é uma fase independente e **infinita**: abra a cena e aperte **Play**. A cena não depende de nenhuma outra — ela mesma cria o jogador, a câmera e a escola ao redor.

O cenário é um colégio vazio de corredores longos, luz fluorescente esverdeada e salas fechadas. Um corredor nunca termina numa parede: ele segue até o fundo escuro e se dobra em cruzamentos que se repetem. Andar para qualquer lado reconstrói a mesma planta, porque a escola é uma função pura da posição na grade — não há layout salvo, e a seed só escolhe o estilo (A, B ou C), nunca o traçado.

Esta é a **Etapa 3**: corredores, cruzamentos e os blocos de 8 × 8 m entre eles, que podem conter uma sala grande, duas salas pequenas ou continuar fechados. As salas abrem para o corredor por portas que giram com **E**. De tempos em tempos um sino toca e a distribuição das salas muda. Entre uma badalada e outra, uma **sala bagunçada** pode nascer no chunk atual; entrar nela três vezes termina a fase.

## Como jogar

| Tecla | Ação |
| --- | --- |
| **W A S D** | Andar |
| **Shift esquerdo** | Correr |
| **Espaço** | Pular |
| **Mouse** | Olhar ao redor |
| **Esc** ou **F1** | Abrir opções |
| **E** | Abrir/fechar a porta à frente |
| **F3** | Mostrar ou ocultar o HUD de depuração |
| **F5** | Tocar o sino na hora (depuração; só no miolo do corredor) |

O jogador nasce no meio de um corredor, olhando para o fundo. A abertura tem o mesmo "acordar" de duas câmeras do resto do projeto: o olho sobe de 1,12 m para 1,65 m enquanto o olhar endireita. Quando chega pelo **elevador especial do Atacarejo**, o `SchoolBootstrap.RequestLyingArrival()` é chamado antes da troca de cena e ele acorda deitado no chão do corredor, com o olho baixo e a câmera inclinada, endireitando ao longo de alguns segundos.

Em Play, as teclas **1–6** pulam para sítios, balneário, atacarejo, escola, rodoviária e shopping (atalho de desenvolvimento, disponível em todas as fases).

## A planta

| Medida | Valor |
| --- | --- |
| Tile do módulo | 4 × 4 m |
| Distância entre corredores | 12 m (3 tiles) |
| Chunk | 24 m (6 × 6 tiles) |
| Chunks carregados | raio de 4 chunks ao redor do jogador (~49 chunks; a sala especial pode pinar mais um ou dois até a entrada) |
| Altura do pé-direito | 3,0 m (A), 3,2 m (C), 3,4 m (B) |

A regra é global: existe corredor onde `célula % 3 == 0` em X ou em Z, e cruzamento onde as duas divisões acontecem. Por isso dois chunks vizinhos sempre concordam na emenda — a borda de um chunk cai sempre sobre um cruzamento.

`SchoolLayout` é quem responde à pergunta "o que existe nesta célula"; `SchoolWorld` transforma isso em chunks:

- constrói o chunk do jogador e os oito vizinhos assim que ele chega;
- termina na hora qualquer chunk a menos de 10 m do jogador (piso e tudo, para nunca pisar no vazio);
- monta os demais chunks aos poucos, alguns tiles por frame, do mais perto para o mais longe;
- descarrega o que sai do raio de visão;
- desloca a origem flutuante quando o jogador se afasta mais de 4 chunks, para as coordenadas não crescerem em caminhadas longas.

## Salas, portas e o sino

Cada bloco de 8 × 8 m entre corredores é decidido por um hash de `(seed, anel, bloco)`: **45%** sala grande (`sala_A`), **25%** duas salas pequenas (`sala_B`) e **30%** bloco fechado. A sala encosta numa das laterais do bloco e a porta cai no meio de um tile de corredor; o layout escolhe a lateral por paridade (`bx + bz + anel`) e nunca deixa dois blocos opostos pedirem a mesma parede do mesmo tile.

- A porta do corredor é uma variante `corredor_*_porta` girada para a parede certa (`0°`, `90°`, `180°` ou `270°`). Dentro dela vive a folha de porta, com a dobradiça na borda; **E** abre e fecha, sempre para o lado oposto ao do jogador. A folha abre até 88° (um pouco antes da perpendicular) e avança 3 cm para trás da dobradiça, para a espessura não entrar no batente quando gira. A folha tem collider próprio, então a porta fechada segura o jogador.
- O batente do lado da sala (`marco_sala`) reveste a face da sala; o forro `batente` atravessa os 0,75 m de parede até o marco do corredor, fechando o vão para a sala não aparecer pelas frestas da folha em visão oblíqua.
- As salas têm mobília viva: carteiras e cadeiras de aluno nas salas grandes, mesa da secretária nas pequenas, e a mesa do professor no fundo das grandes. O arranjo é determinístico por `(seed, anel, sala)`, entra como filho da sala e gira/descarrega junto com o chunk.

O sino é montado em alguns cruzamentos (hash por cruzamento) e toca a cada **60–90 s**, variando por toque. Ao tocar, o anel global muda e os blocos são reconstruídos com o novo hash. O sino só toca com o jogador no **miolo de um corredor** (a até 1,2 m do eixo): dentro de salas, paredes ou vãos de porta o contador congela, e ao voltar ele retoma com 1,5 s de folga. Como os corredores são imutáveis, o piso debaixo do jogador nunca some. **F5** passa pela mesma regra e mostra um aviso quando o toque está pausado.

Quando o sino toca, a escola **pisca**: um dropout escuro curto, com ondulação, rasgos horizontais e dessaturação, cobre a troca. As portas fecham juntas no toque (ninguém fica dentro de um vão) e a reconstrução dos chunks só começa ~0,2 s depois, já com a tela escura; o tempo gasto é medido e aparece no HUD (`rebuild N ms`). O efeito vive em `SchoolShift`, que escreve globais lidas pelo shader `Pixel Lens` — por isso ele entra na captura Dreamcore e nas imagens de `Logs/Escola/` — e o zumbido grave em `SchoolShiftAudio`. A intensidade da distorção é ajustável no `SchoolWorld` (o dropout continua inteiro, porque é ele que cobre o rebuild).

O sino usa a gravação `Assets/Ermo/Resources/Ermo/Audio/sino_escola.wav` — os primeiros 5 s de `sirene_escola_fonte.mp3`, com fade no final. Se o arquivo faltar, `SchoolBellAudio` sintetiza o som por código. O `SchoolShiftAudio` continua sintetizando o tinnitus e o baque grave do deslocamento.

O modelo do sino é uma caixa preta de parede com campana de latão, aro, parafuso central, etiqueta e braço de badalo, inspirado na referência fotográfica do campus. Ele é gerado pelo `exportar_escola.py` junto com os outros detalhes.

Os passos ficam em `SchoolFootsteps`, com cadência por distância (`StepCadence`): só emitem som quando o jogador está no chão e realmente percorre espaço, então parar, esbarrar numa parede, abrir o menu ou pular não gera passo. Correr usa a mesma gravação com pitch cerca de 14% mais alto, ganho maior e a cadência natural de 6,2 m/s. O clipe é `Assets/Ermo/Resources/Ermo/Audio/passos_escola.wav`; a gravação original está em `Assets/Ermo/Audio/passos_corredor_fonte.mp3` e o WAV é um único passo recortado dela.

O áudio das luzes fica em `SchoolLightAudio`: um zumbido contínuo de fluorescente, com volume e pan seguindo a lâmpada mais próxima, e uma camada de crepitação elétrica que sobe com o `SchoolGuide` perto da sala especial. Perto da sala, estalos curtos em 3D saem da lâmpada mais próxima, na cadência do flicker, e o zumbido contínuo abaixa para a crepitação dominar. O zumbido usa `Resources/Ermo/Audio/zumbido_luz.wav` (loop de neon), o flicker usa `crepitacao_luz.wav` e os estalos usam `estalo_luz.wav`; se algum arquivo faltar, o script sintetiza aquele som. As gravações originais ficam em `Assets/Ermo/Audio/zumbido_neon_fonte.mp3` e `pisca_luz_fonte.mp3`.

## A sala bagunçada (Etapa 3)

A fase tem um objetivo sem HUD e sem tutorial: encontrar a **sala bagunçada** e entrar nela **três vezes**. A cada entrada a sala piora; na terceira, a escola cobra a última chamada e a fase termina.

- **Onde aparece:** o `SchoolWorld` escolhe um bloco do chunk em que o jogador está, preferindo um bloco fechado. O bloco vira uma sala grande e a porta nasce no corredor mais próximo, a até ~24 m. A sala pode nascer **no sino** ou, depois do primeiro sino, quando o jogador **cruza para um chunk novo** explorando normalmente — no máximo uma vez a cada 2 sinos. Se já existe uma sala ativa (ou uma instância recém-visitada ainda carregada), nenhuma outra é sorteada, então nunca há duas perto uma da outra. O chunk da sala e o do tile da porta ficam pinados enquanto a sala estiver ativa, então ela não some se o jogador se afastar. A sala deixa de ser sorteada quando ele entra; a instância atual desaparece no próximo sino ou quando o chunk é descarregado.
- **Probabilidade:** a primeira badalada tem 4% de chance, a segunda 34%, a terceira 64% e a quarta é garantida (`SpecialPityBells = 4`). A meta é aparecer entre **2 e 4 badaladas**. Depois de cada visita o mínimo sobe um pouco (6% e 8%), para a segunda e a terceira não demorarem tanto. A rota da exploração é um bônus: começa em **2% por chunk novo** e sobe **0,5% a cada 5 chunks** sem sala, até o teto de **15%** (`SpecialChunkChance`, `SpecialChunkChanceStep`, `SpecialChunkStepChunks`, `SpecialChunkChanceMax`). A rampa persiste entre sinos e volta ao início quando uma sala nasce pela exploração. Continua valendo somente depois do primeiro sino e no máximo **uma vez a cada 2 sinos** (`SpecialChunkMinRing`, `SpecialChunkCooldownBells`). Ela não substitui o sino; sem esse limite, era possível completar as três visitas com um único badalar. A sala ainda pode aparecer pela exploração, mas o sino continua sendo o relógio principal e a garantia de progresso.
- **Se o jogador não entrar:** a sala some depois de **2 badaladas** (`SpecialRoomLifetimeBells`). Isso libera o sorteio para ela nascer em outro lugar no sino seguinte, em vez de ficar perdida num canto já explorado.
- **Luzes como guia:** não há marcador. A porta especial recebe uma luz fria que pisca (`SchoolDoorGlow`) e as lâmpadas do corredor fazem um flicker em degraus, com fase própria por lâmpada. O efeito cresce com a distância do jogador até a porta e com a distância da lâmpada até ele (`SchoolGuide`/`SchoolLamp`). A onda só aparece quando a sala existe de verdade.
- **Teto:** `SchoolBuilder` adiciona uma caixa invisível de colisão em y = 3,0..3,1 em todas as salas. Sem ela, pular de cima de uma mesa atravessava a malha do forro.
- **Progresso diegético:** a sala é sempre a `sala_A`, com a lousa ao fundo. Na primeira visita há um risco de giz no quadro; na segunda, dois; na terceira, três riscos rabiscados. Papéis, livros e uma mochila vão se acumulando no chão (`SchoolSpecialRoom`). A luz da sala muda de verde para amarela e depois vermelha, com flicker crescente.
- **Mobília:** `SchoolFurniture.PlanSpecial` usa a mesma sala grande, mas aumenta a densidade (10–13, 15–19 e 20–25 conjuntos), tomba carteiras/cadeiras e, no terceiro estado, empilha alguns conjuntos. A faixa de entrada de 2,6 m continua livre.
- **Final:** na terceira entrada o jogador perde o controle, a tela sofre uma náusea forte (`SchoolShift` com 3,4 s e intensidade 1,5), o sino bate cinco vezes com tom mais grave e a fase chama `PhaseTransition` para a próxima cena. O destino fica no campo **Next Phase** do `SchoolBootstrap` (padrão: Sítios).
- **Sino manual:** não existe. O sino automático de 60–90 s é o único relógio; **F5** continua sendo o atalho de depuração.
- **Atalho digitado `sino`:** em Play, digitar **sino** na Escola faz nascer a sala bagunçada já na terceira visita; entrar nela dispara o final e chama a próxima fase. Também funciona o atalho **marlon** do Laboratório de jogos.
- As salas bagunçadas normais de ~4% continuam existindo como variação de mobília. A sala especial se distingue pela luz fria na porta, pelo quadro com riscos e pela evolução em três estados.

## Mobília

As quatro peças vêm de `Assets/Ermo/Modelos/modelos_escola/mobilia/` (`.blend` já em escala e com madeira/metal separados) e o exportador grava `Assets/Ermo/Modelos/Escola/Mobilia/`. O `SchoolPrefabs` gera os prefabs `MesaAluno`, `CadeiraAluno`, `MesaProfessor` e `MesaSecretaria` e preenche os campos do `SchoolKit`.

- **Sala A (8 × 8 m):** um corredor de entrada de 1,5 m segue o eixo da porta (z = 0). O hash decide entre sala cheia (4 colunas × 3–4 fileiras — a maioria), esparsa (2 fileiras), quase vazia (0–3 conjuntos soltos) e, em ~4% das salas, totalmente bagunçada. A mesa do professor fica no fundo, deslocada para o lado da janela, virada para as carteiras (gavetas/joelhos para a parede) e deixa **0,78 m livres até a lousa**, o suficiente para o jogador passar atrás dela; a lousa ocupa a parede atrás, centrada com a mesa.
- **Sala B (8 × 4 m):** normalmente coordenação — mesa da secretária girada 180°, de frente para a porta e com a janela atrás. A mesma chance de 4% revira a sala pequena: a secretária sai torta e carteiras/cadeiras soltas ocupam o resto.
- **Sala bagunçada:** a peça principal continua na sala, mas deslocada e girada; carteiras e cadeiras são sorteadas soltas (sem par e com giro total), podendo se sobrepor. Só a faixa de entrada até 2,6 m no eixo da porta fica livre, para o jogador conseguir entrar e sair.
- Carteira e cadeira andam em conjunto; o aluno olha para o fundo (+X) e o jitter de posição/giro é mínimo e determinístico.
- Escalas: mesa de aluno 0,75 m, cadeira 0,90 m, mesa do professor normalizada para 1,00 m de altura (2,06 × 1,02 m) e secretária no tamanho original.
- `SchoolFurniture.Hash` inclui o anel do sino, então cada rebuild também troca o arranjo das salas.
- Os materiais da mobília ligam GPU instancing (`SchoolPrefabs.SyncMaterials`), porque a mesma malha se repete dezenas de vezes por sala.
- A mobília **não** passa pelo `orient_outward` dos módulos da escola. Ela já vem com as faces para fora, e várias peças são superfícies planas de um lado só (tela e teclado do notebook, trackpad, café, papel): inverter pelo volume assinado viraria essas faces para dentro e, com o backface culling, a tela ficaria transparente e a madeira da mesa apareceria pelos vãos do teclado.

## Modelos e materiais

Os 11 módulos básicos vêm de `Assets/Ermo/Modelos/modelos_escola/` (os `.blend` originais, que não são alterados). O exportador `Assets/Ermo/Modelos/Escola/exportar_escola.py` abre cada um, junta as partes, descarta câmeras e luzes e grava um FBX com eixos conhecidos e 1 unidade = 1 metro. O mesmo script **gera** as quatro peças que não existiam em `.blend`: a folha de porta (`porta`), o batente da sala (`marco_sala`), o forro do vão (`batente`) e o sino (`sino`). A lousa da sala grande também é gerada ali e entra no próprio `sala_A` (a sala pequena de coordenação não tem lousa).

```
blender --background --factory-startup --python Assets/Ermo/Modelos/Escola/exportar_escola.py -- todos
```

O script escreve `kit.json` com, para cada peça, o tamanho medido, o pivô, o centro e o tamanho das caixas de colisão, a lista de materiais e a paleta de cores. O `SchoolPrefabs` lê esse arquivo e:

1. ajusta o importador (sem escala extra, sem câmeras, sem luzes, sem materiais automáticos);
2. cria os materiais URP/Lit na paleta, com emissão no painel `luz` e metal no `metal_sino`;
3. monta os prefabs em `Assets/Ermo/Prefabs/Escola/`, com **BoxColliders** (piso, paredes, porta e batente, pilares do cruzamento) — nunca MeshCollider;
4. aninha a folha de porta e o forro do vão nas variantes com porta e o batente da sala nas salas;
5. preenche `Assets/Ermo/Settings/SchoolKit.asset`.

A paleta da escola é inspirada no Campus Monteiro do IFPB. Os nomes `rodape_azul` e `azulejo_azul` vêm dos `.blend` originais, mas o `PALETTE_OVERRIDES` do exportador troca o azul por verde institucional: `rodape_azul` usa `2e7d4f` (faixa dos corredores, cruzamentos e salas) e `azulejo_azul` usa `3c8f62` (azulejo do estilo C). O override é reaplicado quando o kit é regerado, sem alterar os `.blend`.

A porta do corredor foi modelada na parede +X e a da sala na parede x = 0. O exportador gira 180° em Z em cada módulo para cancelar o espelho da conversão FBX → Unity; o `SchoolPrefabs` testa as duas portas com raios e falha se elas caírem no lado errado.

Todas as caixas dos modelos originais estão modeladas de dentro para fora (volume assinado negativo). Na Unity isso descarta a face voltada para o corredor e deixa visível a face do lado oposto: as paredes parecem certas, mas ficam 0,5 m atrás do colisor e as emendas horizontais (faixa de azulejo, cantos do cruzamento, piso) somem em faixas pretas. O exportador inverte as faces de todo objeto com volume negativo e apaga as normais personalizadas. O xadrez do piso é formado por duas lajes complementares por módulo, `granito1`/`granito2` ou `piso_bege`/`piso_bege2`, que não são duplicatas e são mantidas.

## Estilo e luz

A seed escolhe **um estilo para a fase inteira** (`WorldHash.Of(seed + "/escola/estilo") % 3`), não um por chunk: assim não aparecem emendas de altura de parede entre A, B e C.

Cada tile ganha um fluorescente fraco, verde, determinístico por tile: ele respira devagar e muito raramente pisca. O brilho real vem do painel emissivo (`luz`) no forro; a luz direcional é só um sussurro e não faz sombra. Cada porta com sala recebe ainda uma luz fraca logo abaixo do batente: o vão tem 0,75 m de profundidade e a luz do forro não alcança a face voltada para baixo, que antes lia como um buraco preto. As duas emissões usam a keyword **local** `_EMISSION` do URP. O céu é removido e o reflexo padrão é um cubemap quase preto. Uma névoa exponencial escura e densa (`FogDensity = .044`), no estilo dos Sítios, fecha o horizonte em `RenderDistance = (ViewRadius + 1) × 24 m` (120 m com `ViewRadius = 4`); o olho limpa na mesma cor, então um vão não construído lê como escuridão, nunca como buraco. A casca de cada chunk usa materiais autoiluminados discretos na cor base: como o URP no OpenGL só renderiza 32 luzes adicionais por câmera, as salas e corredores distantes continuam visíveis mesmo quando as luzes reais saem do limite; perto do jogador, as luzes reais continuam ativas como destaque.

## Testes

No editor:

- **Ermo → Rebuild School Prefabs** relê o `kit.json`, refaz materiais e prefabs e preenche o kit; **Rebuild School Scene** e **Rebuild School Scene (force)** gravam `Escola.unity`.
- **Ermo → Validate School Layout** confere a planta determinística, os 20 tiles por chunk, os vizinhos de cada corredor, a folga de 1,5 m até as paredes, o spawn livre, o volume assinado das 15 malhas, o piso virado para cima, toda porta com sala atrás, toda sala com porta, o anel do sino mudando a distribuição, o collider de cada detalhe dentro da malha, o forro do vão, a porta fechada bloqueando raios dos dois lados, as 4 peças de mobília no kit e a planta da mobília (limites internos, corredor de entrada livre, sem sobreposição, as três variantes organizadas, a variante bagunçada grande/pequena e a folga de 0,78 m atrás da mesa do professor). Também confere a chance/pity da sala bagunçada (média de 2 a 4 badaladas), os três níveis de mobília e o caso de emenda em que a sala fica num chunk e a porta no vizinho.
- **Ermo → Test School Play Mode** valida a planta, entra em Play Mode, caminha 120 m em linha reta por três cruzamentos e duas emendas, dobra num cruzamento e caminha mais 36 m; no caminho confere que os passos da escola existem e já emitiram som, e que o zumbido das lâmpadas está audível e a crepitação sobe na porta especial. Depois vai até uma porta fechada, confere que ela segura o jogador, mira e abre com `TryInteract` (o mesmo caminho do E), entra na sala, confere que o contador do sino congelou, confere a mobília da sala (peças, malhas, materiais e colliders), tira a captura `11_sala_mobiliada`, volta, confere a retomada com folga, toca o sino e confere o dropout escuro (`10_sino_dropout`), o rebuild adiado, o tempo medido em ms e que as portas carregadas mudaram. No fim, usa `DebugSpawnSpecialRoom` para percorrer as três visitas, abre a porta especial, confere os riscos/mobília de cada estado e o início do final. Grava as capturas Dreamcore em `Logs/Escola/` (`12_sala_especial_*`, `13_sala_especial_*`, `14_final_sala_inicio`, `15_final_sala`).

Em lote (sem `-nographics` quando quiser as capturas):

```
Unity -batchmode -projectPath <projeto> -executeMethod Ermo.Editor.SchoolValidation.Batch -logFile <log>
Unity -batchmode -projectPath <projeto> -executeMethod Ermo.Editor.SchoolPrefabs.RebuildBatch -logFile <log>
Unity -batchmode -projectPath <projeto> -executeMethod Ermo.Editor.SchoolPlayModeValidation.RunBatch -logFile <log>
```
