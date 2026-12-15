# Cisternas → Balneário

## Jogar

1. Aproxime-se de uma cisterna de concreto; a tampa vibra discretamente e água corre muito abaixo dela.
2. Pressione **[E]** para abrir a tampa. O pivo autoral gira **-180° no eixo X**, para cima e para trás.
3. Olhe pela abertura: paredes de concreto viram azulejos azuis e descem além da profundidade possível, até uma piscina iluminada por sol.
4. Pressione **[E]** novamente para descer pela abertura. A transição acontece pela água e o jogador emerge na piscina principal do Balneário.

> Atalho de desenvolvimento: digite **cisterna** durante o jogo para ser teleportado para a cisterna mais próxima (funciona mesmo que o chunk dela ainda não esteja carregado).

O destino é **`Assets/Ermo/Scenes/Balneario.unity`**: um parque aquático procedural contínuo, com streaming de setores, piscinas variadas, jardins, mobiliário e atrações, sem limite externo cercado. O jogador emerge obrigatoriamente no centro livre da piscina principal, sobre um fundo raso com colisão. A trajetória e a animação de emersão permanecem iguais. Veja [BALNEARIO.md](BALNEARIO.md) para referências e regras de distribuição. Voltar a uma seed pelo menu recria **Sitios** e prepara novamente a chegada do balneário correspondente; ainda não há passagem de retorno pela água.

## Regra da passagem

- A cisterna especial só pode existir a partir de **800 m** do spawn. A partir daí a chance é determinística por seed/cisterna e sobe de **20% em 800 m** para **70% em 1.600 m** e **100% em 2.400 m**.
- Como as casas aparecem a cada 180 m e ~72% delas têm cisterna, o candidato médio fica a cada ~250 m; a curva é ajustada por esse espaçamento (`PassageChance`). O teto de 100% é antecipado em um espaçamento de candidato para garantir a saída até 2.400 m.
- A regra é compartilhada com o tobogã especial e a câmara 13 do Atacarejo; a distância é medida a partir da chegada da fase.

## Integração

- A distribuição procedural e os registros salvos continuam iguais. `WorldGeometry` substitui o visual/física das antigas caixas-d'água pelo modelo autoral `Resources/Ermo/cisterna.fbx`; se o modelo faltar, a torre procedural antiga continua como fallback.
- `CisternAccess` guarda o pivo da tampa, o centro da abertura, o som de água e a luz que sobe do poço. A tampa só pode ser usada quando o jogador está perto; ela também é sólida quando fechada.
- O interior visto pela abertura é **geometria real do modelo**, não uma imagem. Qualquer malha cujo nome contenha `agua`/`água`/`water`/`piscina`/`pool` recebe o shader de água animado e não tem colisão; as demais usam o material de concreto. O mergulho termina logo abaixo da superfície dessa água.
- A cisterna continua enterrada, então o terreno abre um **buraco circular sob cada cisterna** (`WorldSampler.CisternsNear` + recorte de células do chunk) e uma **aba de concreto** ao redor esconde a emenda entre o buraco e a casca do modelo.
- `WaterPassage` carrega o destino aditivamente **somente quando o jogador desce pela cisterna**. Ao cruzar, move o mesmo rig de jogador/câmera/captura para a cena de água, desativa a paisagem rural e descarrega a cena dos Sítios; a câmera de saída e a interface viajam com o rig.
- A cena de água fica distante da paisagem original e com seu ambiente desativado até a chegada. Não adiciona sol ou cenário sobre a fase rural enquanto a carga assíncrona acontece.
- Não há segundo jogador, câmera de gameplay duplicada, fade preto ou tela de carregamento. Se a carga demorar, o mergulho espera na região submersa antes de atravessar, sem expor uma cena incompleta.
- O menu pausa a coreografia. Ao trocar a seed, o rig anterior é descartado com segurança, o ambiente de água é desativado e a cena rural volta a ser a cena ativa.

## Aparência e transição

A água no fundo vem do próprio modelo: a malha nomeada como água recebe `ReservoirWater` com `_WellDepth = 0` (superfície escura, ondas pequenas e reflexo do céu), sem colisão. As demais malhas do modelo são concreto. Na aproximação, a tampa vibra em amplitudes pequenas (menos de meio grau), `waterfallClip` toca em loop com passa-baixas a 620 Hz e o filtro da brisa dos Sítios desce até 600 Hz nos últimos metros, sem alterar o resto do ambiente.

Durante a descida, `PixelLens` acrescenta distorção, absorção de vermelho, dispersão e bolhas animadas em espaço de tela, preservando o cenário visível. A passagem de cena acontece junto à água, seguida da emersão para cima no outro lado. O perfil Dreamcore, a captura 640×480/29,97 fps, a interface e o processamento da câmera são preservados.

`WaterImmersionEffects` reproduz `water_jump.wav` ao entrar, ruído grave/borbulhamento contínuo e splash de saída ao cruzar a superfície do destino. Ao caminhar no mundo da água, passos geram respingos procedurais cadenciados pelo deslocamento real. As fontes de áudio presentes na entrada recebem filtro passa-baixas até 650 Hz enquanto submerso; filtros preexistentes são preservados/restaurados. Os efeitos respeitam o volume do jogo e pausam no menu. O ruído subaquático, o splash de saída e os passos na água são sintetizados localmente. Ao emergir, gotas refratam a imagem e escorrem pela lente durante sete segundos. Bolhas são um efeito óptico procedural, não partículas volumétricas simuladas.

### Limites do protótipo

- O fundo da cisterna é geometria real do modelo com uma superfície de água; não há um poço navegável além do reservatório.
- As piscinas do balneário usam captura cúbica HDR local das construções, atualizada periodicamente; não é SSR nem reflexão planar.
- A continuidade usa a água real da cisterna para esconder o remapeamento entre cenas; não é um portal geométrico que permite ver o outro mundo através de uma abertura transparente.
- Não há retorno ao reservatório pelo mundo de água nesta primeira versão.

## Validação

`Ermo → Validate Generation` verifica shaders e inclusão da cena no build. O smoke test batch verifica subida/colisão, carga sob demanda, passagem, isolamento do shader do mar, áudio de entrada/saída, filtro subaquático, gotas, pausa e secagem. Captura `Logs/ErmoUnderwaterPreview.png` e `Logs/ErmoWaterWorldPreview.png` na cópia de validação. O teste batch não avalia a qualidade auditiva/perceptual dos efeitos.
