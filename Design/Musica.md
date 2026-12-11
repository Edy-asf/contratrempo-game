# Música por mapa

Começado em 2026-11-19, a pedido do usuário: antes de compor, entender o tema de cada mapa e a sensação que ele tem
que passar na luta e na exploração. Os esboços ficam em `D:\MusicaTools\faixas\<mapa>\`.

## Regras do jogo que a música precisa respeitar

- A faixa do bioma toca em laço (`TimeMusic`, `MusicSettings.Tracks`); o fim tem que emendar no começo.
- O `Bpm` da faixa vai para o pulso de Kairós (`KairosBeat`), que bate em tempo dobrado acima de 60% da intensidade.
- Na luta, a fita acelera com o multiplicador até 1,35x de pitch no teto (6x). Uma faixa de 145 BPM chega a ~196 BPM
  e sobe ~5 semitons no fim: o tempo base fica entre 140 e 150 e a melodia não pode ficar aguda demais.
- Fora da luta o mundo congela: a fita desce a 0,35 de pitch e some (`FrozenVolume` 0). A exploração hoje é silêncio;
  uma faixa baixa para o mundo parado fica para depois.
- Sem bateria por enquanto (o usuário não gostou de nenhuma das batidas feitas): o ritmo vem do baixo e da melodia.

## Bosque

**O que é:** a primeira coisa que o ÍCARO-9 vê depois da queda. Floresta alienígena de noite, úmida e em névoa, com
copas azul-petróleo, troncos roxos, frutos e fios ciano acesos, flores magenta e o chão violeta. No meio da mata,
ruínas de Kairós engolidas: o templo, os anéis de pedra, o relógio de sol partido, os guardiões da ampulheta. A fauna
foi corrompida pela catástrofe: séculos de fome e mutação em segundos (Orbe, Flor-canhão, Galhada, Explorador Tomado,
Mariposa-lanterna, Golem). O chefe, o Pé-de-Musgo, é um caçador de emboscada que ronda a mata.

**Luta:** a mata inteira acorda contra um invasor de metal, e o tempo acelera. Não é uma luta de máquina contra
máquina (isso fica para Archen Kaedra): é orgânica, de caça. Precisa de urgência e de mistério ao mesmo tempo.
- **Timbres:** madeira percutida, sopro antigo (o povo de Kairós), vidro e sinos (a bioluminescência e o cristal),
  uivo e rosnado (os caçadores) e o órgão para as ruínas sagradas. Os timbres FM e o órgão dos esboços 7 e 8 entram
  como ponte para o som retrô de FPS.
- **Modos:** dórico (escuro, mas com energia e um brilho na sexta maior) para a mata; frígio (o semitom de cima,
  ameaça) para o caçador.
- **Tempo:** 140 a 150 BPM de base.
- **Forma:** 24 compassos em três partes de 8 (apresentação, meio mais largo, clímax mais denso), com o baixo
  mudando de figura em cada parte. O último compasso puxa de volta para o primeiro.

**Exploração (depois):** com o mundo congelado, a música para. Uma ideia é uma cama muito baixa, quase parada, com
o mesmo material da luta: vidro esparso e um bordão grave. Só se o usuário quiser.

### Rodada 1 da luta (2026-11-19, `luta_esbocos.py`; dois instrumentos cada)

1. **Mata viva:** marimba FM com rulos nas notas longas e o baixo slap do esboço 7. Fá# dórico, 144 BPM.
2. **Vaga-lumes:** ocarina e arpejador de vidro que fica mais brilhante até o fim. Ré dórico, 140 BPM.
3. **Predador:** uivo de serra que entra deslizando nas notas longas e o baixo FM rosnando, em 7/8 (2+2+3).
   Mi frígio, 150 BPM.
4. **Templo engolido:** o órgão do esboço 8 com o baixo slap do 7. Dó# menor, 146 BPM.

### Rodada 2 da luta (2026-11-19, `luta_fps.py`)

A rodada 1 não soava como jogo de tiro e tinha coisa demais na melodia. Na 2, o riff é a música e a melodia é um
gancho curto que volta com finais diferentes, com espaço entre as frases. A guitarra é sintetizada em código: corda
pinçada (Karplus-Strong), distorção e caixa, gravada duas vezes (esquerda e direita).

5. **Riff e FM:** riff de guitarra em Mi frígio (chugs, acordes abertos, galope) com o lead FM do esboço 7. 150 BPM.
6. **Darksynth:** baixo de serra em semicolcheias bombeando em cada tempo, com lead de serra de notas longas. Lá menor,
   140 BPM.
7. **Riff e órgão:** guitarra afinada em Ré com paradas secas e tremolo no fim, órgão em acordes e gancho lento.
   146 BPM.
8. **Tremolo:** a guitarra em tremolo é a própria melodia, sobre o baixo slap do esboço 7. Mi menor, 150 BPM.

### Referências do usuário (2026-11-19): "Into the Fire" e "Castle Vein" (Heaven Pierce Her, ULTRAKILL)

Áudio baixado só para análise e apagado depois (andamento, tom, instrumentos separados com Demucs e melodia transcrita
com Basic Pitch). O que serve para o jogo:
- **Into the Fire:** ~161 BPM, Mi (menor com acordes maiores emprestados). Embaixo, acordes de quinta subindo por
  cromatismo (Dó, Sol, Sol#, Lá#, Si) em golpes deslocados, com buracos, nada de colcheias retas. A melodia de 1:27 tem
  uma nota longa por compasso (~1,5 s), entrando no contratempo antes do tempo 3, quase só por graus conjuntos e
  meio-tom (Mi-Fá-Ré-Mi, Mi-Fá-Sol-Ré), e sobe no fim da frase.
- **Castle Vein:** ~191 BPM, Fá menor e Si bemol menor, mudando de tom. O acompanhamento em oitavas bate de 3 em 3
  semicolcheias (2, 5, 8, 11, 14), cruzando o compasso; a guitarra desce por cromatismo a cada dois compassos (Lá#, Lá,
  Sol#, Sol).
- **Regra tirada daí:** ritmo de baixo rápido e deslocado, melodia lenta e simples por cima, tensão de meio-tom,
  harmonia cromática. Cada faixa com um desenho rítmico próprio.

**Decisão do usuário:** o breakcore (estilo ULTRAKILL) fica só na luta do chefe; as salas têm música mais calma.

### Rodada 3: salas mais calmas (2026-11-19, `salas_calmas.py`)

9. **Hemiola:** pluck FM em 3+3+3+3+2+2 sobre uma linha que desce por cromatismo (Mi, Ré#, Ré, Dó#, Dó, Si) e lead
   de serra suave. Mi menor, 160 BPM.
10. **Contratempo:** guitarra limpa em acordes deslocados com buracos e lead FM com uma nota por compasso. Ré menor,
    162 BPM.
11. **Doze por oito:** arpejo de vidro em tercinas e órgão em notas longas. Si menor, 104 BPM (semínima pontuada).
12. **Pergunta e resposta:** piano elétrico FM em meio tempo e um lead de onda quadrada que responde nos buracos.
    Lá menor, 160 BPM.

### Rodada 4: o arpejo de fundo (2026-11-19, `salas_arpejo.py`)

O usuário gostou do instrumento de fundo que "vai e volta" nos esboços 7 (baixo FM em arpejo, subindo e descendo a
cada tempo) e 8 (arpejador de serra). Nesta rodada ele é a base de todas as faixas, com a melodia lenta por cima.

13. **Arpejador de serra:** o do 8, com as três figuras dele (sobe de 4 em 4, sobe e desce, quebrado em oitavas) e o
    brilho abrindo até o fim, sob um lead de serra suave. Mi menor, 160 BPM.
14. **Arpejo FM:** o timbre do baixo do 7, uma oitava acima, em 4 notas subindo e 4 descendo a cada tempo, com o lead
    FM do 7. Ré menor, 158 BPM.
15. **Células e órgão:** arpejador de serra em grupos de 3 notas que cruzam o compasso, sob o órgão em notas longas.
    Si menor, 156 BPM.
16. **Arpejo que respira:** varre duas oitavas (8 notas subindo e 8 descendo), e o brilho abre e fecha a cada 4
    compassos, com um lead de onda quadrada. Lá menor, 160 BPM.

## Recomeço (2026-11-19): estilo de Risk of Rain 2

Pedido do usuário: recomeçar com as fases no estilo das trilhas de Risk of Rain 2 (Chris Christodoulou). Isso
substitui a direção das rodadas 1 a 4. Os princípios vêm do estilo, sem copiar nenhuma faixa:
- rock progressivo misturado com eletrônica;
- a faixa nasce ambiente (colchão de sintetizador, bipes eletrônicos e arpejo analógico filtrado) e cresce em
  camadas até a parte pesada (guitarras distorcidas, baixo junto com elas e bateria de rock);
- uma quebra no meio e a volta maior;
- compassos ímpares (7/8, 5/4) e meio tempo;
- melodia de poucas notas longas.

Bateria sem pratos: bumbo, caixa, tons e shaker, com um baque grave no lugar do prato nas entradas.

Esboços em `ror_bosque.py`:
1. **Sete:** 7/8 (2+2+3), Mi menor, 140 BPM. O arpejador de serra dos esboços 8 e 13, guitarras em acordes e chugs, a
   bateria e um lead de serra.
2. **Esporos:** 4/4 em meio tempo, Fá# menor, 140 BPM. Piano elétrico, sub grave, guitarras em "swell" (volume
   subindo) e a bateria em quebra.
3. **Ruínas:** 5/4 (3+3+2+2), Ré menor, 120 BPM. Guitarra limpa em arpejo, riff pesado, bateria e lead.

### Riffs do Risk of Rain 2 (2026-11-19, `ror_riffs.py`)

O usuário gostou da direção e pediu mais inspirações e riffs de guitarra insanos. Analisei a parte pesada de
"Hydrophobia", "Terra Pluviam" e "Thermodynamic Equilibrium" (Chris Christodoulou). O áudio foi baixado só para a
análise e apagado depois.

**O que as faixas mostram:**
- **Hydrophobia:** ~150 BPM e Lá. A guitarra martela a corda grave solta (Lá com a quinta) em semicolcheias com
  acentos deslocados e quase não sai dela, só com lampejos de Sib e Dó. A bateria toca bumbo e caixa em colcheias.
- **Terra Pluviam:** ~123 BPM e Dó, com Lá e Láb misturados. O riff alterna o Dó grave com notas agudas (Dó, Ré, Sol)
  e o baixo anda por cromatismo (Sol, Sol#, Lá). A caixa fica em meio tempo.
- **Thermodynamic Equilibrium:** ~108 BPM e Sol# menor. A linha principal é de sintetizador, com a mesma nota
  repetida em semicolcheias que muda a cada compasso (Sol#, Dó#, Ré#), sobre uma quebra de bateria muito densa.

**Esboços:**

4. **Pedal:** Lá frígio, 150 BPM.
   - Chugs na corda grave em grupos de 3+3+3+3+2+2, com acordes descendo por cromatismo.
   - Depois o pedal melódico (o Lá grave se alternando com notas agudas) e uma quebra em meio tempo.
5. **Três:** Dó menor, 123 BPM, em meio tempo.
   - O riff é feito de grupos de 3 semicolcheias (o pedal e duas notas) contra o 4 da bateria; o bumbo segue os 3.
   - O riff sobe por cromatismo (Láb, Lá, Sib, Si) antes de voltar.
6. **Tremolo:** Sol# menor, 160 BPM.
   - Tremolo de acordes, galope e uma subida no fim de cada frase, sobre bateria de drum'n'bass.
   - Lead de serra por cima.

### Ajuste do 4 e do 6 (2026-11-19, `ror_v2.py`)

O usuário gostou muito dos instrumentos dos esboços 4 e 6 e pediu três correções:
- a guitarra estava alta demais em relação ao resto;
- no 6, o som da guitarra estava "muito metálico";
- no 4, era preciso trocar o som da guitarra e mudar o riff, que soava estranho.

**Guitarra nova:**
- palhetada mais macia;
- médios na frente (o vale em 420 Hz e o pico em 1,9 kHz é que davam o metálico);
- caixa que corta o chiado acima de ~3,5 kHz;
- acordes só com tônica e quinta, sem a oitava de cima, que fazia o tremolo tilintar;
- volume mais baixo na mistura.

Na mistura do 6, a faixa de 2 a 5 kHz caiu de 33% para ~21%. Há dois timbres para comparar:
- **quente:** médios na frente;
- **escuro:** mais grave e gordo.

**Riff novo do 4:**
- Lá menor (eólio, sem o Sib frígio);
- chugs em 3+3+2 e respostas em Dó, Ré e Mi, com uma descida Sol-Fá-Mi-Ré-Dó no fim da frase;
- pedal melódico com gancho em Lá menor;
- colchão em Am-F-C-G-E.

### 4c e 6c (2026-11-19)

- **6:** está bom. A guitarra subiu um pouco (de 0,065 para 0,08), e por enquanto fica assim.
- **4:** o usuário não gostou do trecho de 0:38 a 0:52 (a parte B), que soava como um ritmo repetitivo estranho.
  - O pedal alternado em semicolcheias saiu.
  - No lugar entrou uma melodia em acordes de 8 compassos, em meio tempo, com notas de tamanhos diferentes e pausas.
  - Os acordes de fundo são Am-F-Am-G-Am-F-C-E, com o arpejo de volta por baixo.

### 4d: riffs novos e solo (2026-11-19, `ror_v3.py`)

O 6 está bom e fica em espera. Para o 4, o usuário pediu riffs novos com os elementos que ele já tem e um solo com
uma guitarra menos metálica, parecida com a do fim de "Risk of Rain" e com notas seguradas e alavanca.

**Análise do fim de "Risk of Rain 2" e do "Risk of Rain" de 2013** (Chris Christodoulou; áudio apagado depois):
- notas longas de 1,2 a 2,6 s, quase sempre entrando por uma curva de 1 a 2 semitons;
- vibrato raso (±0,1 a 0,25 semitom), de 4,5 a 6 Hz, que só começa depois do ataque;
- às vezes um mergulho de alavanca de 3 a 5 semitons, ou uma entrada pela alavanca vindo de 5 semitons abaixo;
- região média, de Mi4 a Fá5;
- timbre com o peso em 400 a 800 Hz, presença em ~2,4 kHz e quase nada acima de 6 kHz.

**Guitarra solo:**
- oscilador contínuo que segue uma curva de altura, com curvas de 1 e 2 semitons, vibrato, alavanca larga, mergulho,
  entrada pela alavanca, ligados e microfonia (a oitava cresce na nota segurada);
- dois estágios de saturação;
- caixa ajustada pelo equilíbrio de faixas da referência.

**Estrutura** (Lá menor, 150 BPM, ~1:41):

| Compassos | Parte |
|---|---|
| 0–16 | introdução e subida |
| 16–24 | **Riff 1**: pedal em 3+3+2 com corrida de notas soltas |
| 24–32 | **Riff 2**: golpes cortados com galope, em meio tempo |
| 32–36 | **Riff 3**: quebra pesada |
| 36–52 | **solo** sobre o **Riff 4** (acordes em 3+3+2 em Am-F-C-G-Am-F-E-E e Am-F-C-G-Dm-F-E-E) |
| 52–60 | Riff 1 com duas guitarras em terças |
| 60–62 | acorde final com mergulho |

### 4e: camadas da introdução nos riffs (2026-11-19, `ror_v3.py e`)

O usuário quis os elementos da introdução no meio dos riffs para dar profundidade, e pediu uma análise honesta.

**Análise:**
- Faz sentido e é a cara do Risk of Rain 2, em que os sintetizadores continuam por baixo das guitarras. Mas não em
  todo lugar.
- A quebra perde força se tudo continuar tocando.
- No solo, o arpejo estava na mesma região da guitarra solo e competia com ela.
- O "piano" da introdução era o arpejo de sintetizador; um piano de verdade (o de armário, de que o usuário gosta)
  funciona melhor agudo e nos vãos do Riff 2.

**O que foi feito:**
- arpejo uma oitava acima no Riff 1;
- colchão suave no Riff 2;
- motivo do piano de armário entrando de leve no fim da introdução e respondendo ao Riff 2;
- um acorde de piano soando pela quebra, que fica sem arpejo;
- arpejo do solo e do final uma oitava acima;
- piano no acorde final.

### 4f (2026-11-19, `ror_v3.py f`)

O usuário não gostou da 4e. Pediu, sobre a 4d quente, o "piano" da introdução (o arpejo de sintetizador dedilhado)
bem mais alto a partir de 1:10, junto da guitarra solo e do riff de base.
- O arpejo entra na segunda metade do solo (compassos 44 a 52).
- Ele está bem mais alto, com o mesmo timbre e a mesma região da introdução.
- Os acentos caem em 3+3+2, junto dos golpes do Riff 4.
- O resto é igual à 4d.

### 4g: final novo (2026-11-19, `ror_v4.py`)

O usuário aprovou a 4f ("ficou muito bom mesmo") e pediu um final novo a partir de 1:23. Até ali a música é a mesma
da 4f.

| Compassos | Tempo | Parte |
|---|---|---|
| 52–56 | 1:23 | volta maior: acordes abertos em 3+3+2 (Am-F-C-E) em meio tempo; o arpejo alto continua; duas guitarras solo em terças com notas longas, curvas, alavanca e microfonia |
| 56–58 | 1:30 | paradas: guitarra, baixo, bumbo e caixa juntos, com silêncio entre os golpes e virada de tons |
| 58–62 | 1:33 | último acorde com o boom; as duas guitarras seguram a nota com microfonia e alavanca larga, e mergulham no fim |
| 62–66 | 1:39 | a introdução volta (colchão, arpejo suave e bipes) e some, então o laço do jogo emenda no começo |

Próximo passo: analisar como estender a música sem ela perder qualidade.

### 4h: versão estendida, combinação 1 (2026-11-19, `ror_v5.py`)

O usuário aprovou o final da 4g e quer testar todas as combinações de extensão. Esta é a primeira: respiro, Riff 5
em 7/8 e solo 2 um tom acima. ~3:20.

| Tempo | Parte |
|---|---|
| 0:00–1:23 | igual à 4g |
| 1:23 | respiro: guitarra limpa dedilhada, colchão e baixo longo; lead suave e o arpejo da introdução voltam crescendo |
| 1:49 | subida: o Riff 1 abafado crescendo, com o riser |
| 1:55 | Riff 5 em 7/8 (2+2+3), com o arpejo alto acentuando os mesmos grupos; na segunda metade, as duas guitarras solo em terças |
| 2:18 | solo 2 em Si menor, mais rápido e com mais alavanca, com o arpejo alto do começo ao fim |
| 2:43 | Riff 1 de volta com as guitarras em terças |
| 2:56 | o final da 4g |

Próximas combinações: sem o respiro, Riff 5 com a bateria de drum'n'bass e solo 2 em Lá menor.

### 4i: cinco camadas a mais (2026-11-20, `ror_v6.py`)

O usuário gostou da 4h e pediu para analisar o que encaixar para fechar a música. A análise por faixas de frequência
mostrou três coisas. O grave caía 5 a 8 dB do arpejo alto (1:10) em diante. Quase nada passava de 6 kHz. O final não
tinha nenhum elemento novo. O respiro era o único trecho com espaço sobrando. O usuário escolheu as cinco camadas
propostas (com medo de estranhar o sino, então saem duas versões, com e sem ele). A 4h continua igual por baixo
(`ror_v5.s4h` com o gancho `add`).

| Tempo | Camada |
|---|---|
| 1:23–1:49 | piano de armário no respiro: baixo em oitava e acorde com pedal; na segunda metade, a melodia junto com o lead suave |
| 1:49–1:55 | violoncelos e contrabaixos em colcheias crescendo, subindo cromaticamente até o Lá, e cordas em trêmulo |
| 1:55–3:09 | sub grave (seno uma oitava abaixo do baixo) seguindo os acordes das guitarras; o grave volta 1 a 3 dB |
| 2:30–3:09 | coro "ah", cordas, violoncelos e contrabaixos crescendo do fim do solo 2; violinos e trompas na volta maior; golpes curtos nas paradas; todos no último acorde (sem tímpanos nem pratos) |
| 3:02–3:09 | sino de cristal (o do menu) nos golpes das paradas e arpejado no último acorde (só na versão com sino) |

**Escolha (2026-11-20):** a música final do Bosque é a `Bosque_RoR_4i_Camadas_quente.mp3` (com o sino). As outras
combinações da extensão não serão testadas.

### 6d: a 6 estendida (2026-11-20, `ror_v7.py`)

O usuário pediu para estender a 6 no mesmo processo da 4. A análise da 6c (Sol# menor, 160 BPM, 1:08) mostrou a
mistura equilibrada, mas pouco material para crescer: um riff só, o tremolo, e o galope, quase só ritmo nos acordes.
Também não havia solo nem final. Regra nova do usuário: cada música tem identidade própria, então nada da guitarra
solo, do coro, do sino ou do arpejo alto da 4i. Primeira combinação: respiro, Riff 6 com pedal melódico e solo de
sintetizador. ~2:41.

| Tempo | Parte |
|---|---|
| 0:00–1:06 | a 6c sem mudança |
| 1:06 | respiro: colchão, piano elétrico, arpejo escuro, só o chimbal do drum'n'bass e o lead suave numa melodia nova (G#m-E-B-F#-G#m-E-C#m-D#) |
| 1:18 | subida: o tremolo abafado crescendo, a bateria voltando |
| 1:24 | Riff 6: nota pedal em Sol# com a melodia nas cordas de cima; o arpejo entra na segunda metade |
| 1:48 | solo num lead de sintetizador (três serras desafinadas e uma quadrada uma oitava abaixo, filtro que abre no ataque, deslizes entre as notas, sem distorção) sobre o tremolo |
| 2:12 | o tremolo com o lead suave do fim da 6c dobrado em terças |
| 2:24 | paradas subindo Si-Dó#-Ré# até o Sol# |
| 2:27 | último acorde com o boom; o sintetizador segura o Sol# e cai |
| 2:30 | a introdução volta e some |

Outras opções para testar: sem o respiro, Riff 6 em meio tempo pesado, solo com a guitarra solo.

### 6e: três trocas do Riff 6 (2026-11-20, `ror_v7.py`, variantes A, B e C)

O usuário achou a 6d "incrível", mas o Riff 6 (1:24–1:48, pedal com notinhas em cima) é a única parte que não
agrada. O resto da 6d não muda; cada arquivo troca só esse trecho.

| Variante | Riff |
|---|---|
| A, meio tempo pesado | acordes longos com cromatismo (Sol#-Sol-Sol#, Mi-Ré#-Mi), subidas no fim das frases, bateria em meio tempo (G#m-G#m-E-F#-G#m-G#m-B-D#) |
| B, acordes com gancho | golpes casados com o bumbo e a caixa do drum'n'bass, resposta subindo e descendo pela escala (G#m-E-G#m-D#) |
| C, melodia em tremolo | uma nota por tempo palhetada em semicolcheias nas cordas de cima, numa guitarra à parte, com o acorde soando por baixo (G#m-E-B-D#-G#m-E-F#-D#) |

**Escolha (2026-11-20):** a C é "a melhor disparada" e é a versão final da 6: `Bosque_RoR_6e_RiffC_quente.mp3`.

## Chefe do Bosque (Pé-de-Musgo), rodada 1 (2026-11-20, `chefe_bosque.py`)

Pedido do usuário: drum'n'bass, no mesmo processo da 4 e da 6 (esboços de ~1 min, ele escolhe, depois estende e soma
camadas). Nada dos elementos marcantes da 4i nem da 6e. Os três têm a bateria de drum'n'bass e a guitarra grave da série.

| Esboço | Tom e BPM | Ideia |
|---|---|---|
| 1 Órgão da mata | Fá menor, 174 | órgão distorcido como voz (um coral sombrio), riffs de guitarra cortados, meio tempo no trecho B, quebra com órgão grave e tambores |
| 2 Bramido | Ré menor, 172 | baixo reese (duas serras desafinadas, filtro mexendo) como riff, metais FM nos golpes e no chamado, rugido da fera na introdução e na quebra |
| 3 Caçada | Dó menor, 170 | em três fases como a luta: espreita, meio tempo com tambores tribais, drum'n'bass cheio, frenesi com caixa rolando; trompa FM sombria com o motivo |

### Rodada 2: variações da Caçada (2026-11-20, `py chefe_bosque.py 3b 3c 3d 3e`)

O usuário gostou mais da 3 e pediu a junção sugerida (o órgão do 1 nas fases da 3) e mais opções.

| Variação | O que muda na 3 |
|---|---|
| 3b Órgão | o órgão distorcido do 1 leva o tema no lugar da trompa (com a oitava de baixo) e faz o coral na espreita e na fase 1 |
| 3c Reese | o baixo reese do 2 nas fases 2 e 3, com o filtro mais rápido no frenesi |
| 3d Queda pesada | a fase 3 vira uma queda em meio tempo: guitarra grave com golpes e respostas, reese lento, tambores grandes |
| 3e Pergunta e resposta | a trompa pergunta com o tema e o órgão responde no alto, nas fases 2 e 3 |

### Escolha e extensão (2026-11-20, `chefe_bosque_v2.py`)

O usuário escolheu a 3c (Caçada com o reese) e pediu para estender; a luta deve durar até uns 4 min, então a faixa tem
3:08 e fecha voltando à espreita, para o laço emendar. Identidade: trompas FM (agora em naipe), reese, tambores
tribais e o rugido; sem tremolo, solo de sintetizador, terças, coro, sino ou guitarra solo.

| Tempo | Parte |
|---|---|
| 0:00–1:02 | a 3c sem mudança |
| 1:02 | a fera some na névoa: batida de coração, reese fechado, a trompa ao longe, rosnado |
| 1:13 | subida: tambores crescendo, guitarra abafada voltando |
| 1:19 | Garras: riff novo com saltos de oitava (Cm-Bb-Ab-G) e o tema B nas trompas em naipe (oitava e quartas abaixo) |
| 1:42 | fase 2 de novo, com o tema A em oitavas e o tema B respondendo |
| 2:04 | quebra: reese abrindo devagar, tambores, rugido e rufo crescendo |
| 2:16 | frenesi final com o tema A em oitavas |
| 2:38 | clímax: o tema B no frenesi |
| 2:49 | golpes finais com silêncio entre eles e a corrida de tambores |
| 2:55 | último acorde, boom e rugido |
| 2:58 | a espreita volta e some |

### Música adaptativa em trechos (2026-11-20, `chefe_trechos.py`)

O usuário temia que a quebra e o final caíssem fora do momento da luta; escolheu a música em trechos, que o jogo troca
pelo estado da luta, sempre na virada do compasso. Ideia dele para a fase 3: o Pé-de-Musgo foge pulando para fora do
mapa, invisível, e volta com um ataque bem na virada para o clímax. Os rugidos saíram da música (o chefe já ruge pelo
jogo). Trechos em `D:\MusicaTools\faixas\bosque\chefe_trechos\` (wav com 3 compassos de cauda e `trechos.json`):

| Trecho | Compassos | Quando |
|---|---|---|
| 0 Entrada | 4 (5,6 s), uma vez | ele espera, ruge e salta para a arena |
| 1 Fase1 | 12, laço | fase 1 |
| 2 Ponte | 2, uma vez | troca para a fase 2 |
| 3 Fase2 | 48, laço | fase 2 (drum'n'bass, Garras, tema B) |
| 4 Fuga | 6 (8,5 s), uma vez | troca para a fase 3: ele some (névoa e subida); o fim é a batida da volta com o ataque |
| 5 Fase3 | 24, laço | começa no clímax e segue no frenesi |
| 6 Fim | 8, uma vez | a morte: último acorde e a espreita sumindo |

Prévia de uma luta simulada: `Bosque_Chefe_Trechos_Previa.mp3`. Os golpes finais (com silêncio) ficaram de fora,
porque depois da morte o acorde tem que vir logo.

### Viradas e jogo (2026-11-20)

O usuário notou o corte seco nas trocas de fase da prévia e sugeriu uma animação do chefe entre as fases. Feito: um
compasso de virada no fim de cada fase (Saida1, golpe em Láb e corrida subindo no meio tempo; Saida2, golpes em Láb e
subida cromática no drum'n'bass), tocado na próxima virada de compasso, e o chefe anima a troca (ruge na 2; foge e volta
com o bote na 3), atacando na primeira batida do laço novo. Arquivos: `ChefeBosque_0_Entrada` a `ChefeBosque_8_Fim`,
copiados para `Assets/Icaro/Resources/Musica/Chefes/PeDeMusgo` (o `BossMusic` toca); fontes copiadas para
`ArteFonte/Musica/Codigo/bosque` e `batalha` (rodar `py chefe_trechos.py` de dentro da pasta, com o ambiente de
`D:\MusicaTools`; grava em `chefe_trechos/` ao lado do script).

### Referência do menu: "The Fire Is Gone" (Heaven Pierce Her, ULTRAKILL; 2026-11-20)

Versão para piano, saxofone e trompete (2:40). Áudio baixado só para análise e apagado depois. O que serve:
- ~89 BPM, Fá maior (lido como Lá menor pelo perfil de tom, porque o Lá pesa muito). Quase não sai do Fá: o baixo
  segura Fá-Dó em quintas longas e uma voz do meio anda por meio-tom, Dó → Dó# → Ré (Fá, Fá aumentado, Fá com sexta) e
  às vezes Si (a quarta aumentada, lídio). Mesmas cinco notas a música inteira (Fá, Lá, Dó, Si, Dó#).
- A mudança de harmonia é a cada 3 tempos, e por cima uma oitava do Fá bate a cada 1,5 tempo (pontuada), cruzando o
  compasso: um relógio hipnótico.
- Melodia esparsa e alta, de fragmentos com meio-tom (Lá-Lá#-Lá), depois os sopros com linhas longas.
- Começa do silêncio, fica num platô e some.
- **Regra tirada daí:** maior, mas inquieto (a voz cromática e a quarta aumentada dão o melancólico; o maior dá a
  esperança), pedal no tom, ostinato pontuado contra a harmonia de 3 tempos, poucas notas.
- Resultado (2026-11-20): "Endpoint", a música do menu (`Resources/Musica/Endpoint.wav`). Caminho até ela: Lume a dois
  (5b) → o piano de feltro do fundo escolhido e mantido → cordas por baixo (5g) → fundo mais alto + harpa + piano grave
  (5l) → versão longa (5m) → melodia enfeitada (5n), em terças (5q, escolhida entre tercinas, arpejos e oitavas) →
  estendida para 3:10 (5s).

## Terceira faixa do Bosque, rodada 1 (2026-11-20, `ror_terceira.py`)

O usuário pediu a terceira e última música das fases do Bosque. Ela segue no estilo Risk of Rain 2 das outras duas:
nasce ambiente, cresce até as guitarras e a bateria sem pratos, quebra no meio e volta maior.

Já existem três faixas do Bosque:
- **Verdant Dial** (a 4i): Lá menor a 150 BPM, com o pedal 3+3+2, o arpejo de serra alto, a guitarra solo, o coro e o
  sino.
- **Undergrowth Protocol** (a 6e): Sol# menor a 160 BPM, com o drum'n'bass, o tremolo, o solo de sintetizador e o piano
  elétrico.
- **The Crossroads**, a música do chefe: Dó menor a 170 BPM, com o reese, as trompas FM e os tambores tribais.

Nenhum desses elementos entra nos esboços abaixo. São ~1 min cada, para escolher a direção.

| Esboço | Compasso, tom e andamento | O que dá a identidade |
|---|---|---|
| 7 Raízes | 12/8 (balanço ternário), Mi dórico, 100 por tempo | marimba de madeira em hemiola (4 contra 3) na abertura e por baixo de tudo, guitarras em galope ternário, ocarina (o sopro antigo de Kairós) na melodia |
| 8 Templo | 7/4 (4+3), Si menor, 132 | órgão de tubos das ruínas: coral sozinho na abertura, acordes por baixo do riff, melodia no registro de flauta (em oitava) na volta; riff em 4+3 |
| 9 Vaga-lumes | 4/4 em meio tempo, Fá menor, 138 | arpejo de vidro em grupos de 5 semicolcheias que escorrega contra o compasso, golpes de guitarra sincopados com silêncio entre eles, lead de pulso com a largura mexendo devagar |

### Rodada 2: o vidro da Vaga-lumes (2026-11-20, `ror_vidro.py`)

O usuário gostou mais do arpejo de vidro da 9 (grupos de 5 semicolcheias contra o compasso, de fundo). Ele quer o
drum'n'bass predominante, mas primeiro quer a melodia mais detalhada. Os esboços já estão a 172 BPM, sem bateria
(vidro, colchão e sub).

Este drum'n'bass vai precisar de um sabor próprio, para não repetir a Undergrowth Protocol nem o chefe.

| Versão | Como o vidro fica mais detalhado |
|---|---|
| 9b Melodia no vidro | a primeira nota de cada grupo de 5 é uma melodia composta (mais longa e forte, com a oitava leve em cima); as outras 4 descem pelo acorde por baixo dela |
| 9c Duas camadas | o vidro em 5 à esquerda e, do compasso 8 em diante, outro em grupos de 3 à direita, uma oitava acima; pergunta e resposta entre os dois; vidro grave nas fundamentais; trinados no fim |
| 9d Harmonia viva | Fm9, Dbmaj7, Bbm9, C7(b9); a figura muda a cada 8 compassos (a original, subindo duas oitavas, 5+5+6 casando com o compasso, vizinhas cromáticas antes dos acentos) e corrida no fim |

### Rodada 3: a melodia da segunda camada (2026-11-20, `py ror_vidro.py e f g`)

A 9c (Duas camadas) foi a melhor. O que o usuário quer melhorar: a camada de cima tinha notas simples e espaçadas, e ele
quer uma melodia mais interessante. Nas três versões, o vidro em 5, o vidro grave e a harmonia continuam iguais.

A camada de cima agora é uma melodia escrita, em quatro frases de 8 compassos:
- A;
- A' enfeitada;
- B sincopada, com notas repetidas e saltos;
- A'' subindo até o Fá6.

Ela vem na frente do arpejo e não descansa mais a cada 2 compassos.

| Versão | Como a melodia é tocada |
|---|---|
| 9e Melodia composta | as notas escritas, cada uma soando pelo tamanho dela |
| 9f Melodia em 3 | a mesma melodia pela figura em grupos de 3 da 9c: cada grupo começa na nota da melodia e enfeita em volta (vizinha de cima e nota do acorde embaixo) |
| 9g Cânone | a 9e com um eco 3 semicolcheias atrás, uma oitava abaixo, do outro lado |

### Rodada 4: o Cânone mais grave e frenético (2026-11-20, `py ror_vidro.py h i`)

O usuário escolheu a 9g (Cânone) e pediu três coisas: descer uma oitava (estava agudo demais), deixar a melodia mais
cheia e deixá-la mais frenética.

- **Registro:** a melodia desceu uma oitava e agora fica entre Dó4 e Si bemol 5.
- **Corridas:** as notas longas viram corridas de semicolcheias até a nota seguinte. Elas sobem ou descem pela escala,
  fazem voltas em torno da nota ou arpejam o acorde quando o salto é grande. A quantidade cresce a cada frase:
  - A: só as notas longas, cerca de 87 notas;
  - A': quase todas, cerca de 119;
  - B: as síncopes ficam e ganham subidas, cerca de 80;
  - A'': quase tudo em semicolcheias, cerca de 113.
- **Eco do cânone:** toca só as notas da melodia original, 3 semicolcheias atrás e do outro lado, para as corridas não
  embolarem.

| Versão | Diferença |
|---|---|
| 9h | só as corridas |
| 9i | as corridas mais uma terça por baixo nas notas principais e em toda a última frase |

Rodada 4b (`py ror_vidro.py j k`): o usuário quis ouvir a segunda camada mais aguda, como no Cânone. As mesmas corridas da 9h/9i voltaram para a oitava original (Dó5 a Si bemol 6): 9j sem terças, 9k com terças.

### Rodada 5: drum'n'bass por baixo da 9k (2026-11-20, `ror_vidro_dnb.py`)

O usuário escolheu a 9k (Cânone agudo, frenético e com terças) e pediu para somar a batida de drum'n'bass e outros
elementos. A versão desta faixa é "líquida", para não repetir o 2-step reto com tremolo da Undergrowth Protocol nem o
reese e os tambores tribais do chefe.

O que ela tem:
- **Batida quebrada:** bumbo deslocado, caixas fantasma rolando entre o 2 e o 4, chocalho em semicolcheias com acentos,
  sem pratos.
- **Sub-baixo:** seno com um pouco de harmônico, para aparecer no celular, deslizando entre as notas numa linha própria
  por acorde, com pulos de oitava.
- **Guitarras quentes** nos golpes sincopados da Vaga-lumes, baixas na mistura.
- **Frase B em meio tempo pesado.**
- Subidas, viradas com toms e boom nas entradas.

Forma: só o vidro (0–3), subida (4–7), A com o drum'n'bass (8–15), A' (16–23), B em meio tempo (24–31) e A'' com tudo
(32–39).

| Versão | Diferença |
|---|---|
| 9l Líquido | batida mais leve; as guitarras só no B e no A'' |
| 9m Jungle | batida mais picada (mais fantasmas, bumbo dobrado, rufos de caixa); guitarras desde o A'; parada de meio compasso antes do A'' |

### Rodada 6: segunda camada inteira nova (2026-11-20, `ror_vidro_v2.py`)

O usuário gostou das corridas e do jeito frenético, mas não da camada: pediu uma segunda camada inteira nova, mantendo
a corrida. O resto continua como na 9m (vidro em 5, vidro grave, colchão e o drum'n'bass Jungle com sub e guitarras).

Antes, as corridas eram enchimento entre as notas de uma melodia lenta. Agora a corrida é a própria melodia: motivos em
semicolcheias que se repetem transpostos pela harmonia. As notas fortes têm terça por baixo e o eco do cânone. Nas três:
- a frase B é sincopada;
- a última frase sobe mais;
- o fim é um Fá6 longo.

| Versão | Ideia da melodia |
|---|---|
| 9n Gancho | motivo curto (nota longa e uma onda subindo) que volta em cada acorde, alternado com uma descida e com uma figura de nota repetida; cada frase acaba numa subida |
| 9o Cascata | pergunta e resposta: nota longa que vira trinado e, no compasso seguinte, uma cascata de duas oitavas |
| 9p Tocata | movimento perpétuo: semicolcheias o tempo todo, a nota de cima de cada tempo fazendo a melodia e a de baixo pedalando; varreduras de arpejo e voltas |

### Versão estendida da Cascata (2026-11-20, `ror_vidro_longa.py`)

O usuário escolheu a 9o Cascata com o drum'n'bass Jungle. Para a extensão, pediu duas partes:
- uma de subidas e descidas seguidas;
- outra de subidas em sequência com uma transição rápida, recomeçando numa nota diferente.

Ele aprovou a proposta: a escada mudando de tom de verdade. A música ficou com 2:41 a 172 BPM, em 114 compassos de
1,395 s.

| Compassos | Tempo | Trecho |
|---|---|---|
| 0–7 | 0:00 | introdução e subida |
| 8–39 | 0:11 | a 9o (A, A', B em meio tempo, A'') |
| 40–55 | 0:56 | Ondas: nota longa e corrida de meio compasso, depois cascatas de um compasso, depois ondas contínuas de duas oitavas |
| 56–63 | 1:18 | respiro: vidro, sub longo, chocalho, notas longas com eco; virada |
| 64–87 | 1:29 | Escada: quatro degraus de 6 compassos (Fá, Sol, Lá e Si bemol menor; boom em cada um) |
| 88–103 | 2:03 | clímax: A' e A'' com terças em tudo |
| 104–105 | 2:25 | Fá longo e boom |
| 106–113 | 2:28 | a introdução sumindo, para o laço |

Cada degrau da escada tem:
- cinco compassos de duas subidas por compasso, cada compasso começando uma nota acima;
- um compasso de transição na dominante do tom seguinte: floreio descendo, golpe de guitarra e rufo com toms.

O último degrau desce numa cascata grande de volta para Fá menor. A bateria aperta a cada degrau: mais chocalho e o
bumbo dobrado.

### Ondas e Escada refeitas (2026-11-20, `ror_vidro_longa2.py a b`)

O usuário não gostou de como ficaram as partes que sugeriu. Na primeira tentativa, as corridas eram escalas retas e
soavam como exercício, e a transição era só um floreio. Só essas duas partes mudaram.

**Ondas (0:56):**
- Duas vozes de vidro em movimento contrário que se cruzam no meio do compasso: uma sobe enquanto a outra desce.
- Na primeira metade, a nota longa com trinado da Cascata volta a cada dois compassos.
- No fim, as ondas são contínuas, de duas oitavas.

**Escada (1:29):** seis blocos de 4 compassos. Cada bloco tem:
- três compassos da mesma figura em sequência: corrida de 6 notas até uma nota segurada, duas vezes por compasso, com
  golpe de guitarra e bumbo na nota segurada; cada compasso começa um grau acima;
- a transição rápida: um glissando em sextinas, um corte seco (o sub, a guitarra e a bateria param, fica a subida) e um
  rufo.

Cada bloco recomeça noutra nota e noutro acorde. O último fica em Dó maior e entrega ao clímax.

| Versão | Escada |
|---|---|
| 2a | tudo em Fá menor; os blocos em Fm, Ab, Db, Eb, Fm e C |
| 2b | os mesmos blocos subindo de tom a cada dois (Fá, Fá, Sol, Sol, Lá, Lá) e o Dó maior no fim |

### No lugar da Escada (2026-11-20, `ror_vidro_longa3.py c d e`)

O usuário gostou muito das Ondas da 2b e não gostou da Escada em nenhuma das duas versões. A ideia de escada foi
abandonada. Os compassos 64–87 (1:29 a 2:03) ganham três ideias novas, sobre a 2b. As três usam uma harmonia própria,
para contrastar com o resto: Db Eb Fm Fm Db Eb C C, em três voltas.

| Versão | Como é |
|---|---|
| 3c Meio tempo | O peso. Bateria em meio tempo com o chocalho correndo, as guitarras numa linha melódica grave e o vidro cantando o gancho da Cascata por cima. Nos últimos 8 compassos volta o drum'n'bass com as cascatas. |
| 3d Tema novo | Uma melodia nova e cantada, em notas longas com saltos. Cada nota longa termina numa corridinha de 4 notas até a próxima. Drum'n'bass cheio por baixo, guitarras seguradas, e a melodia em oitavas na última volta. |
| 3e Polirritmo | Células de 3 semicolcheias (3+3+3+3+4) cruzando o compasso, com bumbo e golpes de guitarra nos acentos. Ganha terças e depois a segunda voz das Ondas respondendo. |

### Ápice com as ondas cruzadas (2026-11-20, `ror_vidro_longa4.py a b`)

Da rodada 3, a 3e Polirritmo foi a melhor. O trecho de que o usuário mais gostou foi o da segunda camada de 1:06 a
1:12 (compassos 47–51): duas vozes de vidro em movimento contrário que se cruzam, a de cima com terças. Ele quer mais
disso, como o ápice da música.

O clímax (88–103, 2:03 a 2:25) virou esse ápice: 16 compassos de ondas cruzadas, com variações da mesma ideia.
- A onda de 1:06.
- A mesma invertida: a de cima desce enquanto a de baixo sobe.
- Ondas curtas de 4 notas.
- Uma onda que sobe um degrau a mais no fim de cada frase.

Na segunda metade, as duas vozes têm terças. As duas ficam sempre na mesma oitava, para se cruzarem de verdade. O resto
da música é a 3e.

| Versão | O que muda |
|---|---|
| 4a | só o ápice |
| 4b | as ondas cruzadas já entram nos últimos 4 compassos do polirritmo (1:57), anunciando o ápice |

### Versão definitiva e mistura (2026-11-20)

A 4b Ápice é a definitiva. O usuário pediu para afinar a mistura: há coisas baixas demais sendo engolidas por outras.

**Como a mistura funciona agora** (`ror_vidro_longa.py`, `mix_out`):
- Sai em 15 faixas com nome: vidro_arpejo, vidro_grave, melodia, melodia_tercas, segunda_voz, eco, colchao, sub,
  bumbo, caixa, chocalho, toms, guitarras, glitch e efeitos.
- A bateria foi separada em bumbo, caixa, chocalho e toms (`split_drums`). Os grupos que eram normalizados juntos
  continuam juntos (`group`), e o equilíbrio interno não muda.
- Os ganhos em dB por faixa ficam em `D:\MusicaTools\faixas\bosque\mix_cascata.json`.
- `--stems` grava cada faixa separada, antes do compressor e do limitador do master, na escala da mistura.

**Primeiro ajuste, feito pela medição** (`Bosque_Vidro_Cascata_Final_Mix1`, faixas em
`stems_Bosque_Vidro_Cascata_Final_Mix1`). Antes dele, o bumbo era a faixa mais alta, acima da melodia, e puxava o
compressor do master.

| Faixa | Antes | Ajuste |
|---|---|---|
| bumbo | mais alto que a melodia | −3 |
| segunda_voz | ~5 dB abaixo da melodia no ápice | +4 |
| chocalho | quase sumindo, ~−33 dB | +5 |
| vidro_arpejo | | +3 |
| melodia_tercas | | +2 |
| guitarras | | −2, disputam o médio com o vidro |
| colchao | | −2 |

Esperando o usuário dizer o que subir e o que baixar.

## Música em etapas (2026-12-10)

Pedido do usuário: as músicas passam a tocar em etapas, como a do chefe e como no ULTRAKILL. Decisões dele: a etapa
sobe pelo progresso da sala (só avança), fora da luta toca a versão calma (a mesma música, abafada), uma música por
bioma em capítulos por sala, e por enquanto recortando as faixas atuais. O motor é a `StagedMusic`
(`Design/Referencia/Sistemas.md`). Para as faixas novas, compor já pensando nos trechos: uma calma que dê para tocar
em laço sem a bateria, três etapas que cresçam, entradas curtas entre elas e um fim que leve de volta à calma.
Os cortes do Bosque saíram de uma análise por compasso (graves, médios, agudos, ataques e novidade de timbre) e da
estrutura dos scripts (`ror_v5.py`, `ror_v7.py`, `ror_vidro_longa4.py`).
