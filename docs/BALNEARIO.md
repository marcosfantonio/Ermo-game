# Balneário procedural contínuo

## Água, rádios e tobogãs

- Piscinas usam água **turquesa vívida e translúcida**: o piso de mosaico aparece sob a película, com ondas suaves, Fresnel, brilho solar e reflexão cúbica HDR local. A superfície não é um mosaico pintado nem SSR/reflexão planar. A água não aparece na própria captura.
- As piscinas têm **profundidades variadas**: a lagoa de chegada continua rasa (0,77 m), os toboáguas deságuam em 2,82 m, há bacias de mergulho de **2,2–3,0 m** com prateleira rasa de 0,55–0,90 m na lateral oeste e variações rasas de **0,55–1,0 m**. O mergulho retorna à altura de nado e a prateleira rasa permite ficar em pé na parte mais rasa.
- Cada piscina tem uma **escada de degraus** na saída norte reservada, feita no modelo `Escadapiscina.blend` e dividida nas collections **Metal** (corrimãos) e **Plastico** (degraus). A antiga escada de blocos submersos e a escada metálica procedural foram removidas. A geometria escolhe o trecho mais reto e convexo da metade norte e alinha a escada pela normal da parede, em vez de usar o índice fixo da curva, para ela não nascer torta nem afastada da borda. O FBX de execução é `Assets/Ermo/Resources/Ermo/escada_piscina.fbx`. O apoio fica sobre a borda, os degraus entram na água e **E sobe um degrau por vez** (segurar E/W continua a subida; S desce; Espaço solta com salto). O prompt aparece apenas quando o jogador está dentro d'água junto à escada.
- A escada de acesso aos tobogãs foi refeita como uma escada de verdade: degraus mais fundos, espelhos fechados, longarinas contínuas dos dois lados, corrimãos, balaústres e **postes de sustentação até o piso**, além de patamares alinhados ao último degrau. Nada flutua.
- Nos tobogãs, a película de água é transparente, com reflexos Fresnel, ondulações irregulares e espuma discreta nas bordas/queda, sem listras brancas periódicas. A queda segue uma curva descendente até a piscina.
- As calhas, quedas, cascata de pedra e fontes usam `Assets/Ermo/Audio/cachoeira.wav` em loop espacial. O som de água corrente é distribuído **por dentro de toda a extensão do tobogã** e uma fonte acompanha o banhista durante a descida.
- Sem placas de texto ou dicas de controles durante a exploração, exceto o prompt contextual **E** junto à escada da piscina; **Esc/F1** pausa e mostra apenas o nome da fase.
- Cada mesa existente tem 18% de chance determinística por seed/posição de receber um rádio pequeno, mas um rádio só nasce a pelo menos **20 m** de outro do mesmo setor e deixa **20 m** de folga nas emendas, então nunca se aglomeram. Toca `Resources/Ermo/Audio/balneario.mp3`, em loop e com posição inicial variável, som 3D, faixa de 340–3100 Hz, compressão e distorção. O MP3 original em `Assets/Ermo/Audio` é preservado.
- No topo de cada tobogã, **E** inicia a descida deitada, acelerando conforme a inclinação, seguida de mergulho e recuperação da postura na piscina. O menu pausa a descida. Não há prompt de texto.
- Uma lâmina animada acompanha o fundo dos tobogãs e derrama na piscina. Apoios da própria calha ficam abaixo dela; apoios que cruzariam outra descida são omitidos. No trecho intermediário, colunas de uma estrutura de tubulação superior atravessam as laterais do trajeto, mantendo o centro livre para deslizar.
- O tobogã especial só pode existir a partir de **800 m** da chegada. A chance por setor com tobogã segue a mesma curva das outras saídas: **20% em 800 m**, **70% em 1.600 m** e **100% em 2.400 m**. Como só um em cada quatro setores de 160 m tem tobogã (candidato médio a cada ~640 m), a chance é ajustada por esse espaçamento com `PassageChance`, mantendo o mesmo ritmo médio das demais fases.
- A validação batch também verifica início apenas no topo, pausa, término na água, restauração da câmera, ausência de placas e disponibilidade da música.

`Assets/Ermo/Scenes/Balneario.unity` é o segundo cenário. **Não é um parque fechado nem uma cópia repetida do parque inicial**: o mundo é amostrado por coordenadas, com setores gerados durante a exploração e descartados à distância. Não há cerca externa, portão delimitando a fase ou borda final navegável.

A passagem pela cisterna continua com o mesmo jogador, câmera e animação. A chegada é sempre no centro desobstruído da lagoa inicial: água a 0 m, fundo a −0,55 m e piso externo a 0,22 m.

## Geração e streaming

- `BalnearioLayout` combina seed e coordenada inteira do setor em um hash FNV-1a; usa um `System.Random` privado. A ordem de visita não altera a geração nem o RNG de Sítios.
- Cada setor mede **160 × 160 m**. As coordenadas são assinadas, incluindo o lado negativo dos eixos. Ao retornar a um setor descartado, ele é reconstruído com o mesmo conteúdo.
- Há quatro composições: lagoas orgânicas com cascata, piscinas familiares com brinquedos/fontes, conjuntos de toboáguas e jardins tranquilos com praça elevada. Posições, quantidade, formatos e tamanhos das piscinas variam; não se replicam cinco piscinas em posições fixas.
- As piscinas pertencem ao interior do setor e respeitam separação e acessos. Caminhos principais são amostrados em **coordenadas globais**, com extremidades compartilhadas, portanto continuam entre setores sem portões ou degraus na junção.
- `WaterWorld` mantém uma janela **5 × 5**, até 25 setores, priorizando os próximos. A chegada é construída primeiro; os demais avançam por etapas entre frames, inclusive durante o preload rural.
- Setores incompletos ficam ocultos. O setor sob o jogador é concluído antes de permitir uma lacuna de colisão, inclusive em teletransportes de depuração. Raízes, malhas e colisores distantes são liberados; materiais/texturas são compartilhados pela janela inteira.
- Uma **origem flutuante** recentraliza jogador e geometria após longos percursos, preservando o endereço lógico e evitando perda progressiva de precisão. A água conserva sua fase óptica e o deslocamento não conta como passo.
- Névoa própria do balneário acompanha a distância de setores prontos, escondendo o limite temporário do streaming. O conjunto é um **meio-dia claro e ensolarado**: céu azul-turquesa saturado, nuvens brancas, disco solar quente, névoa azul-clara mais aberta, sol alto e forte, preenchimento ambiente elevado e materiais mais vibrantes (paving areia clara, mosaico turquesa, gramado tropical, fibra laranja/azul/amarela). Não muda a atmosfera de Sítios.
- Reiniciar a exploração rural, inclusive com a mesma seed, prepara novamente a piscina inicial. Não reutiliza como chegada a posição distante da exploração anterior.

## Composição visual e referências

As oito fotos de `Assets/referencias/` orientam formas, cores e organização espacial. A pasta não contém modelos 3D ou mapas de textura separados. Geometrias e texturas repetíveis são geradas pelo código; as fotos não são coladas inteiras nas superfícies.

| Referências | Elementos usados |
| --- | --- |
| `1.jpg` | Piscinas sinuosas, passeios acompanhando suas bordas, ilhas verdes, agrupamentos de palmeiras e quiosques de palha. |
| `1.webp`, `2.jpg` | Toboáguas tubular laranja e aberto azul, apoios, juntas aparentes e torre metálica com escadas. |
| `3.jpeg` | Cogumelos com tampo arredondado azul e filetes de água; acabamento de pedra. |
| `4.jpeg`, `5.jpeg` | Vegetação tropical, cascata, mobiliário branco, guarda-corpos de madeira e praças locais elevadas com rampa. |
| `6.jpg`, `7.jpg` | Arcos coloridos, fontes e estrutura infantil com escorregador. |

O gramado é o fundo contínuo do mundo. Pavimentação fica nas faixas orgânicas junto às piscinas, nos caminhos curvos e nas praças de serviço — **não numa laje retangular cobrindo o cenário inteiro**. As faixas das piscinas substituem o gramado com recortes coincidentes, em vez de duas superfícies quase coplanares disputando profundidade. As palmeiras têm ráquis e folíolos separados; cadeiras têm encosto aberto; coberturas de palha têm inclinação e franja. Guichês, lanchonetes e áreas de sombra aparecem como paradas locais, sem uma entrada monumental repetida.

## Regras de distribuição

- A lagoa de chegada não recebe brinquedos ou decoração em seu centro.
- Piscinas têm recorte real no chão, fundo e paredes de mosaico separados, borda clara e prateleira rasa nas bacias fundas. A saída é a **escada de degraus com corrimãos metálicos** encaixada em uma parede reta da borda norte, sem blocos submersos adicionais.
- Cada saída tem um caminho reservado até o passeio principal. Candidatos de piscina que bloqueiam essas conexões são rejeitados.
- Mesas/sombrinhas e duplas de espreguiçadeiras são propostas nas bordas, voltadas para a água e com afastamentos variáveis, não em uma grade uniforme.
- As reservas são discos de **1,9 m** para grupos de mobiliário, **1,7 m** para palmeiras e **1,05 m** para arbustos. Grupos têm **0,65 m** adicionais entre si e mantêm a borda da piscina desobstruída. As copas podem se sobrepor acima da circulação, como nas fotos.
- Vegetação nasce em pequenos grupos fora dos passeios e das faixas pavimentadas das piscinas. Não há cortina de árvores seguindo um perímetro retangular.
- Torres, desembocaduras, quiosques, praças elevadas e rampas têm áreas reservadas antes da decoração. Guarda-corpos protegem somente desníveis e atrações, nunca os limites dos setores.
- Respingos de passos dependem da piscina do setor atual; caminhar no piso seco não reproduz passos na água. Dentro d'água, `Assets/Ermo/Audio/andar_agua.wav` toca como leito contínuo, iniciado e acelerado pelo mesmo compasso de passos do caminhante (a corrida aumenta o pitch para acompanhar a passada maior). Nadar ou sair da água silencia o leito.

## Testes

**Ermo → Validate Balneario Layout** verifica 128 seeds de chegada e 128 endereços distantes: determinismo, quatro temas, quantidades variáveis, profundidades fundas/rasas com prateleira, escada de degraus na saída norte, som distribuído nas calhas, coordenadas negativas, circulação, afastamentos e continuidade dos passeios nas bordas.

Em uma cópia isolada do projeto:

```
Unity -batchmode -nographics -projectPath <copia> -executeMethod Ermo.Editor.BalnearioValidation.RunBatch -logFile <log>
```

O teste físico verifica fundos sem tampa, prateleira rasa, escada de piscina (alcance, degraus, subida passo a passo, apoio no deck e retorno ao estado de caminhada), caminhada entre setores, rampa de praça elevada, viagem distante, descarregamento, origem flutuante e reconstrução da origem. Sem `-nographics`, também captura `Logs/ErmoBalnearioArrival.png`, `Logs/ErmoBalnearioOverview.png`, `Logs/ErmoBalnearioStairs.png` e `Logs/ErmoBalnearioLadder.png`; a vista aérea usa uma distância de névoa maior só para inspeção. O teste completo `ErmoPlayModeValidation.RunBatch` continua verificando a travessia rural → água, efeitos e captura Dreamcore.

Ainda não há natação livre, reflexos planares das construções, fluido físico ou controlador dedicado de descida nos toboáguas. Quiosques são cenográficos. A água dos reservatórios não foi alterada.
