# Atacarejo

Supermercado atacadista infinito: a maior parte acesa como um atacarejo real, com setores inteiros
sem energia. A fileira acesa continua marcando a SAÍDA falsa; a rota fria leva à câmara 13.
Fase independente: a cena `Assets/Ermo/Scenes/Atacarejo.unity` monta o próprio jogador
(mesma câmera Dreamcore do Sítio) e não depende de nenhuma outra fase.

## Jogar

- Menu **Ermo > Jogar o Atacarejo** (abre a cena e dá Play), ou abrir `Atacarejo.unity` e dar Play.
- **WASD** andar, **Shift** correr, **Espaço** pular, **mouse** olhar, **E** usar, **Esc/F1** pausa.

1. O jogador acorda no vestíbulo, diante dos caixas. Dica: "As luzes acesas levam à saída."
2. A fileira acesa (x = 4) leva à porta **SAÍDA** (z = 62). "Aperte E para sair" abre a porta para a
   antessala do bloco de docas. No fundo dela fica um **elevador normal**, com a placa **TÉRREO**:
   "Aperte E para chamar o elevador" abre as portas; ao entrar, o painel **no centro da parede
   lateral da cabine** (um painel vertical com oito botões redondos salientes em duas colunas)
   oferece "Aperte E para subir". Se apertar com a porta ainda aberta, ela termina de fechar antes da animação. Abrir e
   fechar as portas toca `elevator_door` e dura o mesmo tempo do som. A subida é falsa: dez segundos
   de `elevator_sound` com `metal-shaking` e tremor, luzes piscando, a câmera continua livre para
   olhar em volta, a campainha de chegada toca e as portas reabrem no mesmo lugar. O elevador não
   sai do mercado.
3. Placas azuis "13 →" e luzes frias levam a uma **câmara 13 ativa**. No fundo dela, no lugar da
   antiga entrada de funcionários, fica o **elevador especial**, igual ao da SAÍDA falsa, com
   **TÉRREO** no painel e **ENTRADA DE FUNCIONÁRIOS** acima. Chamar, entrar e fechar a porta
   funcionam do mesmo jeito; o painel lateral oferece "Aperte E para descer" e a porta fecha antes
   da animação. Com a cabine ainda acesa, a descida especial fica dez segundos com `elevator_sound`
   e `metal-shaking` chacoalhando; só então a música para, a luz branca apaga, as luzes de
   emergência vermelhas acendem e a cabine despenca de verdade por um túnel escuro de 104 m cavado
   sob o piso da câmara (com anéis de concreto). A cabine cai em queda livre acelerada por cerca de
   4 s até perto do fundo, com tremor, blur forte, o som de vento do tobogã especial (`descendo`)
   subindo de volume e pitch e o `metal-shaking` contínuo; no impacto o `car_crash` toca e a cabine
   e o jogador desaceleram juntos nos últimos 10 m com um solavanco e motion blur ainda mais
   fortes, a tela escurece e ele acorda deitado na Escola.
4. A câmara 13 não nasce em todo bloco: os candidatos ficam em uma grade de 4×4 setores (128 m) e só
   são ativados a partir de **800 m** de qualquer chegada (vestíbulo ou freezer). A chance determinística
   por slot sobe de **20% em 800 m** para **70% em 1.600 m** e **100% em 2.400 m**, ajustada pelo
   espaçamento de 128 m com `PassageChance`. Slot inativo é loja comum: sem câmara, rota fria, luzes
   frias ou reserva do elevador. A fileira da SAÍDA falsa continua periódica.
   O elevador especial é a única saída do mercado.

## Identidade (reconstrução, não explicação)

O mercado parece funcional. A estranheza vem de detalhes esparsos, nunca de texto explicativo:

- A maior parte do galpão tem energia; alguns setores inteiros não têm. As luzes da rota continuam acesas.
- Carrinhos abandonados em posições improváveis, caixas caídas, etiquetas de preço tortas ou sem produto.
- Caixas registradoras seguem bipando sozinhas; faixas genéricas de oferta penduradas no teto.
- O alto-falante começa com anúncios comuns e, com o tempo, repete setores, anuncia produtos
  que não existem e perde o fim das frases. Ele nunca fala com o jogador.
- A câmara 13 é uma falha de classificação: o 13 se repete em etiquetas e identificações, e produtos de
  outro setor aparecem na câmara fria. Não há explicação.

## Configurar (Inspector, sem código)

Cena `Atacarejo.unity` → objeto **Atacarejo** → componente **Atacarejo Bootstrap**:

| Campo | Padrão | Efeito |
|---|---|---|
| Arrival / Arrival Yaw | `(0, 0.1, -8)`, `0` | Onde o jogador acorda (coordenadas da planta). |
| Next Phase → Scene Path | `Assets/Ermo/Scenes/Escola.unity` | Cena carregada pelo elevador especial da câmara 13. Precisa estar na Scene List. |
| Next Phase → Use Scene Spawn | ligado | Ligado: a cena decide onde nascer. Na Escola o jogador acorda deitado no corredor. |

## Ligar fases entre si

As fases podem vir em qualquer ordem e cada uma tem o seu gatilho. Três peças genéricas servem a todas:

- `PhaseDestination` — cena + spawn opcional, serializável (exponha um no Inspector da sua fase).
- `PhaseTransition.Go(destino, corDoFade)` — fade, carrega a cena no lugar da atual, posiciona o jogador
  se pedido, reabre a tela. `PhaseTransition.Busy` e o evento `PhaseTransition.Arrived`.
- `ScreenFade.Instance` — cor por cima de tudo, sobrevive à troca de cena.

Para entrar no Atacarejo a partir de qualquer gatilho:

```csharp
PhaseTransition.Go(new PhaseDestination { scenePath = AtacarejoWorld.ScenePath }, Color.black);
```

Se a cena de destino já tiver um `FirstPersonWalker`, o Atacarejo usa esse jogador em vez de criar outro.

## Código

| Arquivo | Função |
|---|---|
| `AtacarejoBootstrap` | Entrada da fase: monta o jogador, guarda chegada e próxima fase, pausa |
| `AtacarejoWorld` | Setores de 32 m ao redor do jogador, origem flutuante, névoa cinza exponencial suave nos corredores espelhados, hand-off para a próxima fase |
| `AtacarejoLayout` | Planta determinística por seed: corredores, energia por setor, rotas, câmara 13 ativa por `PassageChance`, saída |
| `AtacarejoBuilder` | Instancia os prefabs de um setor e acende as luminárias |
| `AtacarejoDressing` | Câmara 13, salão do frigorífico, vergas e o recheio do dia a dia: carrinhos, etiquetas, faixas e caixas |
| `AtacarejoElevatorRig` | Geometria compartilhada dos elevadores: fachada, portas, cabine, luz, placa TÉRREO, botão externo, painel lateral vertical com 8 botões redondos, túnel escuro e luzes de emergência vermelhas no elevador especial |
| `AtacarejoElevator` / `ElevatorButton` | Máquina de estados, porta fechando antes das animações, viagem normal, descida especial para a Escola, câmera livre, luzes piscando/apagadas, blur de queda, prompt e E |
| `AtacarejoLights` | Luzes que piscam: suave, doente, quase morta |
| `AtacarejoAudio` | Zumbido, música, passos de sapato no concreto, portas |
| `AtacarejoAnnouncer` | Alto-falante: falas, legenda, dica inicial e a degradação gradual dos anúncios |
| `AtacarejoUse` / `AtacarejoExitDoor` / `ColdDoor` | Mira + E; botões de elevador; porta SAÍDA; porta com dobradiça |
| `AtacarejoSounds` | Todos os sons sintetizados em código, incluindo motor e campainha do elevador |
| `PixelLetters` | Letreiros em pixel 5x7 feitos de malha (não use `TextMesh`: atravessa paredes) |
| `AtacarejoKit` + `Settings/AtacarejoKit.asset` | Prefabs do kit |

Modelos: `Assets/Ermo/Modelos/Atacarejo/gerar_atacarejo.py` (Blender) gera `.blend`, `.fbx` e `kit.json`;
**Ermo > Rebuild Atacarejo Prefabs** cria materiais URP e prefabs a partir deles.

## Testar

Com a Unity fechada: `testar_atacarejo.bat` (ou `testar_atacarejo.bat semblender` para pular o Blender).
Caminhos diferentes: `set UNITY=...` / `set BLENDER=...` antes. Com a Unity aberta: **Ermo > Test Atacarejo Play Mode**.

Etapas: modelos (Blender) → prefabs → validação da planta (rotas sem bloqueio, portas fechando os vãos,
luzes de rota intactas, vão de 2 m do elevador especial) → Play Mode (acorda no vestíbulo, passos,
SAÍDA abre a antessala, elevador normal chama/entra/fecha/sobe falsamente/reabre, câmara 13 ativa
abre/fecha/reabre, elevador especial desce/flutua/cai/fade e acorda deitado na Escola). Resultado em
`Logs/atacarejo-status.txt`; relatório e capturas em `Logs/Atacarejo/`.
