using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Os planos do trailer de 90 s (estrutura aprovada pelo usuário em 2026-12-07; ver Design/Trailer.md).
    public static class TrailerShots
    {
        public static readonly List<TrailerShot> All = new List<TrailerShot>
        {
            // Começo do Arquipélago: do alto da escadaria, atrás do Peregrino (de costas, olhando o mar), o horizonte
            // inteiro; a câmera chega devagar perto dele
            new TrailerShot
            {
                Id = "arquipelago_vista",
                Title = "Arquipélago: a vista da escadaria do Peregrino",
                Scene = "Via_Grade",
                Anchor = "NPC_Peregrino",
                Duration = 7f,
                From = new TrailerKey(new Vector3(-3.5f, 2.9f, -7.2f), new Vector3(8f, 9f, 0f), 55f),
                To = new TrailerKey(new Vector3(-2.7f, 2.3f, -5.1f), new Vector3(5f, 6f, 0f), 52f),
            },

            // Reconhecimento: um quadro parado na âncora, para comparar lugares com os candidatos do pedido
            // ("cand=nome@Âncora|...") antes de escolher onde gravar
            new TrailerShot
            {
                Id = "lugares",
                Title = "Reconhecimento de lugares",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 0.05f,
                From = new TrailerKey(new Vector3(0f, 1.8f, 0f), Vector3.zero, 60f),
                To = new TrailerKey(new Vector3(0f, 1.8f, 0f), Vector3.zero, 60f),
            },

            // Gameplay: na Clareira da Queda (arena 1 do Bosque), um grupo vem pelo lado aberto; o jogador atira no
            // primeiro, joga a Singularidade no meio do grupo, segue o puxão e a explosão e acaba com quem sobrou
            new TrailerShot
            {
                Id = "singularidade",
                Title = "Gameplay: a Singularidade puxando um grupo",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 6f,
                Play = Singularity,
            },

            // Gameplay frenética na Clareira da Queda: vários tipos de inimigo em lugares diferentes, o jogador
            // correndo (50% mais rápido), deslizando, pulando e com dash, a mira virando rápido de um alvo para outro;
            // a Singularidade no meio do grupo e inimigos saindo do chão no meio da luta
            new TrailerShot
            {
                Id = "mapa",
                Title = "Mapa do lugar no log",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 0.05f,
                Play = Map,
            },


            // Planos das habilidades para a montagem do combate (pedido do usuário em 2026-12-08: Retorno, Fôlego,
            // Singularidade, Disco, Pisão e Eco; sem a Égide, a Sobrecarga e o Canhão). Todos na Clareira da Queda.
            new TrailerShot { Id = "retorno", Title = "Habilidade: Retorno de Kairós", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 6.5f, Play = Rewind },
            new TrailerShot { Id = "folego", Title = "Habilidade: Fôlego de Kairós", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 6.5f, Play = Slow },
            new TrailerShot { Id = "pisao", Title = "Habilidade: Pisão Sísmico", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 5.5f, Play = Stomp },
            new TrailerShot { Id = "eco", Title = "Habilidade: Eco Holográfico", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 6f, Play = Decoy },
            new TrailerShot { Id = "disco", Title = "Habilidade: Disco de Caça", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 4.5f, Play = Disc },

            // Armas e mapas (pedido do usuário em 2026-12-08: as akimbos e a escopeta em outros mapas, como o
            // Arquipélago). O roteiro acha sozinho um trecho livre perto da âncora (TrailerPlay.Settle).
            new TrailerShot { Id = "akimbos_bairro", Title = "Akimbos Ion no Bairro Inclinado", Scene = "Via_Grade",
                Anchor = "Arena_Bairro", Duration = 6.5f, Play = AkimbosBairro },
            new TrailerShot { Id = "escopeta_anel", Title = "Escopeta Liberdade no Anel Partido", Scene = "Via_Grade",
                Anchor = "Arena_AnelPartido", Duration = 6f, Play = ShotgunRing },
            new TrailerShot { Id = "escopeta_ponte", Title = "Escopeta Liberdade na Ponte Colossal", Scene = "Via_Grade",
                Anchor = "Arena_PonteColossal", Duration = 6f, Play = ShotgunBridge },
            new TrailerShot { Id = "akimbos_cemiterio", Title = "Akimbos Ion no Cemitério de Anéis", Scene = "Via_Grade",
                Anchor = "Arena_Cemiterio", Duration = 6f, Play = AkimbosCemetery },

            // A abertura inteira como no jogo (a queda da cápsula, o terminal e o despertar), e depois o Ícaro olha a
            // fumaça da cápsula e a cratera até o mundo congelar sozinho (OpeningTimeRun); a edição corta os trechos
            new TrailerShot { Id = "abertura", Title = "Abertura: queda, terminal, despertar e o tempo parando",
                Scene = "Via_Grade", Anchor = "", Duration = 86f, Warmup = 1f, Opening = true, Play = Awakening },

            // Lugares (bloco 30–42 s): o Templo dos Mineiros (sala 6 do Bosque) e a curva logo depois da caverna do
            // segundo portal dos Picos (ponto Chegada_VilasDoAlto). Enquadramento escolhido pelos candidatos.
            new TrailerShot { Id = "templo", Title = "Lugares: Templo dos Mineiros", Scene = "Via_Grade",
                Anchor = "Arena_06_Templo_dos_Mineiros", Duration = 5f,
                From = new TrailerKey(new Vector3(0f, 7f, -35f), new Vector3(12f, 0f, 0f), 60f),
                To = new TrailerKey(new Vector3(0f, 6.2f, -31f), new Vector3(10f, 0f, 0f), 60f) },
            // A boca do túnel da caverna do portal fica em (-440, 262, -4995) no mundo (planta Macico_Vilas_Caverna.json +
            // k_High); o caminho segue para o leste e faz a curva da descida
            new TrailerShot { Id = "picos_curva", Title = "Lugares: a curva para as Vilas do Alto", Scene = "Picos_Teste",
                Anchor = "", Duration = 6f,
                // Mais à frente no caminho e virada para a cidade (pedido do usuário em 2026-12-08: de onde estava, o
                // paredão escondia Archen Kaedra, que fica ao sul, em (-364, -6513))
                From = new TrailerKey(new Vector3(-341.8f, 272f, -5051.1f), new Vector3(6f, 181f, 0f), 60f),
                To = new TrailerKey(new Vector3(-330.2f, 272f, -5080.5f), new Vector3(6f, 181.4f, 0f), 60f) },

            // Final: a tela de título (o eclipse e o nome CONTRATEMPO), sem o "pressione qualquer tecla"
            new TrailerShot { Id = "titulo", Title = "Final: o eclipse e CONTRATEMPO", Scene = "Via_Grade", Anchor = "",
                Duration = 8f, Warmup = 1f, Opening = true, TitleScreen = true },

            // A regra: ele entra na Clareira da Queda, a sala começa de verdade (o domo sobe, o multiplicador começa a
            // correr no visor, os inimigos saem do chão) e ele começa a lutar
            new TrailerShot { Id = "regra", Title = "A regra: o domo sobe e o multiplicador corre", Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda", Duration = 9f, LiveRooms = true, ShowHud = true, Play = Rule },
            // Ameaça: a sala do chefe do Bosque (Clareira de Anéis) de verdade; o Pé-de-Musgo surge e ataca
            new TrailerShot { Id = "ameaca", Title = "Ameaça: o Pé-de-Musgo", Scene = "Via_Grade",
                Anchor = "Arena_08_Clareira_de_Anéis", Duration = 20f, LiveRooms = true, ShowHud = true, Play = Threat },
            new TrailerShot
            {
                Id = "mao",
                Title = "Teste da mão das habilidades",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 5f,
                Play = Hand,
            },

            new TrailerShot
            {
                Id = "mao_disco",
                Title = "Teste da mão do Disco de Caça",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 5f,
                Play = HandDisc,
            },

            new TrailerShot
            {
                Id = "soco",
                Title = "Teste do soco: knockback, atordoamento e parry",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 13f,
                Play = Punch,
            },

            new TrailerShot
            {
                Id = "pequenos",
                Title = "Teste da Mariposa e do Carrapato maiores, com o voo novo da Mariposa",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 16f,
                Play = SmallEnemies,
            },

            new TrailerShot
            {
                Id = "combate",
                Title = "Gameplay: luta corrida com vários inimigos",
                Scene = "Via_Grade",
                Anchor = "Arena_01_Clareira_da_Queda",
                Duration = 9f,
                Play = Combat,
            },
        };

        // Mapa do lugar no log (pedido "shot=mapa anchor=<objeto>"), para montar os roteiros
        static IEnumerator Map(TrailerPlay p)
        {
            p.Heading = 0f;
            p.LogMap(-40f, 40f, -40f, 40f, 1f);
            yield return p.StartRecording();
        }

        // Teste da mão das habilidades: a Singularidade (a esfera carrega na palma e sai dela) e o Canhão de Plasma
        // (segura a tecla, a carga fica na palma, solta com o coice)
        static IEnumerator Hand(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(3f, -10f), 0f, 2f);
            GameObject a = p.Spawn("Inimigo_Vagante", p.At(2f, 6f));
            p.Spawn("Inimigo_Vagante", p.At(4.5f, 7f));
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();
            p.Look(p.At(3f, 6.5f) + Vector3.up * 1.2f, 0.2f);
            yield return p.Wait(0.5f);
            p.Ability(AbilityType.Singularity);
            yield return p.Wait(2f);
            p.AbilityKey(AbilityType.PlasmaCannon, true);
            yield return p.Wait(1.3f);
            p.AbilityKey(AbilityType.PlasmaCannon, false);
            yield return p.Wait(1.2f);
        }

        // Teste da mão do Disco de Caça: arremesso, o disco ricocheteia e volta, a mão pega
        static IEnumerator HandDisc(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(3f, -10f), 0f, 2f);
            p.Spawn("Inimigo_Vagante", p.At(1f, 4f));
            p.Spawn("Inimigo_Vagante", p.At(5f, 6f));
            p.Spawn("Inimigo_Vagante", p.At(3f, 9f));
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();
            p.Look(p.At(3f, 6f) + Vector3.up * 1.2f, 0.2f);
            yield return p.Wait(0.5f);
            p.Ability(AbilityType.Glaive);
            yield return p.Wait(4.5f);
        }

        // Teste do soco (PlayerMelee): um soco em cada um de dois Orbes que chegam juntos (knockback e faíscas do
        // atordoamento), depois vira para trás e dá parry nos tiros de dois Exploradores, que voltam ciano para eles
        // Teste dos inimigos pequenos (2026-12-08): dois Carrapatos (BodyScale 1,6) vêm pelo chão e levam tiro; depois
        // a câmera acompanha cada Mariposa (BodyScale 1,5, voo novo em órbita lenta) um pouco antes de atirar nela
        static IEnumerator SmallEnemies(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(4f, -14f), 0f, 4f);
            p.Untouchable(true);
            var ticks = new List<GameObject>
            {
                p.Spawn("Inimigo_Carrapato", p.At(2f, -5f), 1f),
                p.Spawn("Inimigo_Carrapato", p.At(6f, -4f), 1f),
            };
            var moths = new List<GameObject>
            {
                p.Spawn("Inimigo_Zangao", p.At(-2f, 4f) + Vector3.up * 3f, 1f),
                p.Spawn("Inimigo_Zangao", p.At(4f, 8f) + Vector3.up * 4f, 1f),
                p.Spawn("Inimigo_Zangao", p.At(9f, 4f) + Vector3.up * 3f, 1f),
            };
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            foreach (GameObject tick in ticks)
            {
                for (float t = 0f; t < 2.5f && tick && tick.activeInHierarchy; t += Time.deltaTime)
                {
                    p.Look(tick.transform.position + Vector3.up * 0.5f, 0.08f);
                    p.Fire(t > 0.5f);
                    yield return null;
                }

                p.Fire(false);
            }

            foreach (GameObject moth in moths)
            {
                for (float t = 0f; t < 4f && moth && moth.activeInHierarchy && moth.GetComponent<Unity.FPS.Game.Health>().CurrentHealth > 0f;
                     t += Time.deltaTime)
                {
                    p.Look(moth, 0.1f);
                    p.Fire(t > 1.6f);
                    yield return null;
                }

                p.Fire(false);
                yield return p.Wait(0.3f);
            }

            yield return p.Wait(1f);
        }

        static IEnumerator Punch(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(3f, -12f), 0f, 4f);
            var orbs = new List<GameObject>
            {
                p.Spawn("Inimigo_Cascudo", p.At(1.6f, -6.5f), 0.6f),
                p.Spawn("Inimigo_Cascudo", p.At(5f, -5f), 0.6f),
            };
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();
            p.Look(orbs[0], 0.1f);

            // 1. Anda até o Orbe mais perto e soca quando ele chega; vira para o outro e soca também
            foreach (GameObject orb in orbs)
            {
                for (float t = 0f; t < 3f && orb && orb.activeInHierarchy &&
                                   Vector3.Distance(p.PlayerPosition, orb.transform.position) > 2.6f;
                     t += Time.deltaTime)
                {
                    p.Look(orb.transform.position + Vector3.up * 0.4f, 0.06f);
                    p.RunTo(orb.transform.position, false);
                    yield return null;
                }

                p.Stop();
                Debug.Log($"[Ícaro] Trailer: soco {(p.Punch() ? "dado" : "falhou")}");
                yield return p.Wait(0.8f);
            }

            yield return p.Wait(0.6f);

            // 2. Vira para trás, onde dois Exploradores atiram; os Orbes, agora fora de vista, saem do plano para não
            // entrar na frente. Cada tiro que chega perto leva o parry
            p.Stop();
            p.Spawn("Inimigo_Vagante", p.At(1.5f, -21f), 0.8f);
            p.Spawn("Inimigo_Vagante", p.At(5f, -22f), 0.8f);
            p.Look(p.At(3f, -21.5f) + Vector3.up * 1.2f, 0.12f);
            yield return p.Wait(0.5f);
            foreach (GameObject orb in orbs)
                p.RewindUnspawn(orb);
            int parries = 0;
            for (float t = 0f; t < 6f && parries < 3 && p.Alive().Count > 0; t += Time.deltaTime)
            {
                if (p.ShotIncoming(3f) && p.Punch())
                {
                    parries++;
                    Debug.Log($"[Ícaro] Trailer: parry {parries}");
                }

                yield return null;
            }

            yield return p.Wait(1.2f);
        }

        static IEnumerator Combat(TrailerPlay p)
        {
            // Faixa limpa do meio da clareira (mapa no log, "shot=mapa"): x de -1 a 9, z de -22 a 10, com a rampa do
            // platô à esquerda; o jogador começa no fundo olhando para a frente (+z)
            p.Heading = 0f;
            p.Teleport(p.At(3f, -21f), 0f, 3f);
            GameObject moth = p.Spawn("Inimigo_Zangao", p.At(-0.5f, -6f) + Vector3.up * 2.5f);
            p.Spawn("Inimigo_Vagante", p.At(2f, 14f));
            p.Spawn("Inimigo_Vagante", p.At(4.5f, 15f));
            p.Spawn("Inimigo_Vagante", p.At(3f, 17f));
            p.Spawn("Inimigo_Cascudo", p.At(15f, 3f), 0.04f);
            p.Spawn("Inimigo_Cascudo", p.At(16f, 6.5f), 0.04f);
            GameObject moth2 = p.Spawn("Inimigo_Zangao", p.At(9f, 12f) + Vector3.up * 3.5f);
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            // 1. Corre para a frente e derruba a Mariposa da esquerda
            p.RunTo(p.At(4f, -8f));
            p.Look(moth, 0.12f);
            yield return p.Wait(0.3f);
            p.Fire(true);
            yield return p.Wait(0.55f);
            p.Fire(false);

            // 2. Vira rápido para os Orbes que chegam pela direita e desliza para a frente atirando
            p.RunTo(p.At(4f, -1f));
            p.Look(p.NearestAhead(70f, 60f), 0.07f);
            yield return p.Wait(0.1f);
            p.Slide(0.6f);
            p.Fire(true);
            yield return p.Wait(0.5f);
            p.Look(p.NearestAhead(70f, 60f), 0.07f);
            yield return p.Wait(0.45f);
            p.Fire(false);

            // 3. Pula do deslize e joga a Singularidade no grupo de Exploradores
            p.Jump();
            Vector3 group = p.GroupCenter(p.At(3f, 15f), 5f);
            p.Look(group + Vector3.up * 0.8f, 0.08f);
            yield return p.Wait(0.3f);
            Debug.Log($"[Ícaro] Trailer: Singularidade {(p.Ability(AbilityType.Singularity) ? "lançada" : "falhou")}");
            yield return p.Wait(0.25f);
            p.Look(group + Vector3.up, 0.15f);
            p.Stop();

            // 4. Um Golem sai do chão lá no fundo e um Explorador à direita: recua com dash, atirando no Explorador
            Vector3 right = p.At(11f, 5f);
            p.Emerge("Inimigo_Golem", p.At(5f, 20f), 0.3f);
            p.Emerge("Inimigo_Vagante", right);
            yield return p.Wait(1f);
            p.Look(right + Vector3.up * 1.2f, 0.07f);
            p.Run(-150f);
            yield return p.Wait(0.1f);
            p.Dash();
            p.Fire(true);
            yield return p.Wait(0.3f);
            p.Stop();
            p.Look(p.NearestAhead(40f, 60f), 0.08f);
            yield return p.Wait(0.6f);
            p.Fire(false);

            // 5. O Golem e a outra Mariposa, andando de lado para a esquerda
            p.Run(-90f, false);
            p.Look(p.NearestAhead(35f, 15f), 0.09f);
            yield return p.Wait(0.15f);
            p.Fire(true);
            yield return p.Wait(0.45f);
            p.Stop();
            yield return p.Wait(0.4f);
            p.Look(moth2 ? moth2 : p.NearestAhead(50f, 15f), 0.08f);
            yield return p.Wait(0.8f);
            p.Fire(false);
        }

        static IEnumerator Singularity(TrailerPlay p)
        {
            // Na Clareira da Queda, olhando para o lado aberto (120°): o grupo começa junto a 7–10 m, parado (mundo
            // congelado) até a luta começar com a gravação
            p.Heading = 120f;
            p.Teleport(p.At(0f, -3f), 0f, 4f);
            p.Spawn("Inimigo_Vagante", p.At(-1.6f, 4f));
            p.Spawn("Inimigo_Vagante", p.At(1.3f, 4.5f));
            p.Spawn("Inimigo_Vagante", p.At(-0.3f, 6f));
            p.Spawn("Inimigo_Vagante", p.At(2.3f, 6.6f));
            p.Spawn("Inimigo_Vagante", p.At(-2.5f, 6.8f));
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.RunTo(p.At(-1.2f, -3.4f), false);
            p.Look(p.NearestAhead(35f));
            yield return p.Wait(0.15f);
            p.Fire(true);
            yield return p.Wait(0.4f);
            p.Fire(false);

            // A Singularidade no meio do grupo ainda junto; a câmera segue o puxão e a explosão
            p.Look(p.GroupCenter() + Vector3.up * 0.8f);
            yield return p.Wait(0.25f);
            p.Ability(AbilityType.Singularity);
            yield return p.Wait(0.25f);
            p.Look(p.GroupCenter() + Vector3.up * 1f);
            yield return p.Wait(2f);

            // Quem sobrou à frente
            p.Look(p.NearestAhead(35f));
            yield return p.Wait(0.3f);
            p.Fire(true);
            yield return p.Wait(1.1f);
            p.Fire(false);
        }

        // Retorno: derruba dois Exploradores correndo, o Golem chega e acerta em cheio (aviso vermelho), e ele volta no
        // tempo: a fita corre para trás, os Exploradores voltam à vida e ele volta ao começo; sai de lado com dash
        static IEnumerator Rewind(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(4f, -16f), 0f, 3f);
            GameObject a = p.Spawn("Inimigo_Vagante", p.At(2f, -3f), 0.2f);
            GameObject b = p.Spawn("Inimigo_Vagante", p.At(6.5f, -1.5f), 0.2f);
            GameObject golem = p.Spawn("Inimigo_Golem", p.At(4f, 2f), 0.3f);
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.RunTo(p.At(4f, -7f));
            p.Look(a, 0.1f);
            yield return p.Wait(0.25f);
            p.Fire(true);
            yield return p.Wait(0.5f);
            p.Look(b, 0.08f);
            yield return p.Wait(0.6f);
            p.Fire(false);

            // O Golem em cima: o golpe
            p.Look(golem ? golem.transform.position + Vector3.up * 2f : p.At(4f, -3f), 0.1f);
            p.Fire(true);
            yield return p.Wait(0.55f);
            p.Fire(false);
            p.Stop();
            p.HurtPlayer(70f, golem);
            yield return p.Wait(0.35f);
            Debug.Log($"[Ícaro] Trailer: Retorno {(p.Ability(AbilityType.TimeRewind) ? "usado" : "falhou")}");
            yield return p.Wait(1.1f);

            // De volta ao começo, agora sabendo o que vem: derruba os dois de novo e foge do Golem com dash
            yield return ShootAt(p, Next(p, 60f), 0.5f, 0.08f);
            yield return ShootAt(p, Next(p, 60f), 0.5f, 0.08f);
            p.Run(-90f);
            yield return p.Wait(0.05f);
            p.Dash();
            yield return ShootAt(p, golem, 1f, 0.1f);
            p.Stop();
        }

        // Fôlego: Exploradores e Mariposas abrem fogo de longe; com os tiros no ar, o mundo fica lento e ele anda de
        // lado entre os tiros quase parados, derrubando um por um
        static IEnumerator Slow(TrailerPlay p)
        {
            p.Heading = 120f;
            p.Teleport(p.At(0f, -2f), 0f, 3f);
            p.Spawn("Inimigo_Vagante", p.At(-3f, 6f));
            p.Spawn("Inimigo_Vagante", p.At(0.5f, 7.5f));
            p.Spawn("Inimigo_Vagante", p.At(3.5f, 6f));
            p.Spawn("Inimigo_Zangao", p.At(-2f, 4f) + Vector3.up * 2.5f, 0.6f);
            p.Spawn("Inimigo_Zangao", p.At(2.5f, 3.5f) + Vector3.up * 3f, 0.6f);
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.Look(p.GroupCenter() + Vector3.up * 1.5f, 0.2f);
            yield return p.Wait(1.5f);
            Debug.Log($"[Ícaro] Trailer: Fôlego {(p.Ability(AbilityType.TimeSlow) ? "usado" : "falhou")}");
            yield return p.Wait(0.35f);

            p.Run(90f, false);
            for (int i = 0; i < 5; i++)
            {
                GameObject target = p.NearestAhead(60f);
                if (!target)
                    break;
                p.Look(target, 0.07f);
                yield return p.Wait(0.15f);
                p.Fire(true);
                yield return p.Wait(0.5f);
                p.Fire(false);
                if (i == 2)
                    p.Run(-90f, false);
            }

            p.Stop();
            yield return p.Wait(1f);
        }

        // Pisão: corre para o grupo, pula e desce de uma vez no meio dele; a onda joga todos para trás
        static IEnumerator Stomp(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(4f, -16f), 0f, 3f);
            p.Spawn("Inimigo_Vagante", p.At(2.5f, -4f), 0.6f);
            p.Spawn("Inimigo_Vagante", p.At(5.5f, -3.5f), 0.6f);
            p.Spawn("Inimigo_Vagante", p.At(4f, -1.5f), 0.6f);
            p.Spawn("Inimigo_Cascudo", p.At(1f, -1f), 0.15f);
            p.Spawn("Inimigo_Cascudo", p.At(7f, -1f), 0.15f);
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.RunTo(p.At(4f, -4f));
            p.Look(p.GroupCenter() + Vector3.up * 1.2f, 0.12f);
            yield return p.Wait(0.9f);
            p.Jump();
            yield return p.Wait(0.1f);
            p.LookYaw(0f, 40f, 0.08f);
            yield return p.Wait(0.3f);
            Debug.Log($"[Ícaro] Trailer: Pisão {(p.Ability(AbilityType.Stomp) ? "usado" : "falhou")}");
            p.Stop();
            yield return p.Wait(0.45f);

            // Os que voaram para trás
            p.Look(p.NearestAhead(70f), 0.1f);
            yield return p.Wait(0.3f);
            p.Fire(true);
            yield return p.Wait(0.7f);
            p.Look(p.NearestAhead(70f), 0.08f);
            yield return p.Wait(0.8f);
            p.Fire(false);
        }

        // Eco: os Orbes vêm rolando para cima dele; ele solta o holograma e esquiva para a direita; os Orbes e os
        // Exploradores atacam o holograma e ele derruba todos de lado
        static IEnumerator Decoy(TrailerPlay p)
        {
            p.Heading = 0f;
            p.Teleport(p.At(3f, -12f), 0f, 3f);
            p.Spawn("Inimigo_Cascudo", p.At(1f, 2f), 0.25f);
            p.Spawn("Inimigo_Cascudo", p.At(4f, 3f), 0.25f);
            p.Spawn("Inimigo_Cascudo", p.At(6.5f, 1.5f), 0.25f);
            p.Spawn("Inimigo_Vagante", p.At(2f, 8f));
            p.Spawn("Inimigo_Vagante", p.At(6f, 9f));
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.Look(p.GroupCenter() + Vector3.up, 0.15f);
            p.Fire(true);
            yield return p.Wait(1.1f);
            p.Fire(false);

            // Esquiva para a direita soltando o holograma
            p.Run(90f, false);
            yield return p.Wait(0.08f);
            Debug.Log($"[Ícaro] Trailer: Eco {(p.Ability(AbilityType.Decoy) ? "usado" : "falhou")}");
            yield return p.Wait(0.3f);
            p.Stop();
            Vector3 holo = HoloDecoy.Instance ? HoloDecoy.Instance.transform.position : p.At(3f, -12f);
            p.Look(holo + Vector3.up * 0.8f, 0.12f);
            yield return p.Wait(1.2f);

            // Os atraídos em volta do holograma, de lado
            for (int i = 0; i < 4; i++)
            {
                GameObject target = p.NearestAhead(50f);
                if (!target)
                    break;
                p.Look(target, 0.08f);
                yield return p.Wait(0.1f);
                p.Fire(true);
                yield return p.Wait(0.55f);
                p.Fire(false);
            }

            yield return p.Wait(0.5f);
        }

        // Disco: quatro Exploradores espalhados num arco; o disco ricocheteia de um para o outro e volta para a mão
        static IEnumerator Disc(TrailerPlay p)
        {
            p.Heading = 120f;
            p.Teleport(p.At(0f, -4f), 0f, 3f);
            GameObject first = p.Spawn("Inimigo_Vagante", p.At(-1f, 5f));
            p.Spawn("Inimigo_Vagante", p.At(-5f, 8f));
            p.Spawn("Inimigo_Vagante", p.At(1f, 11f));
            p.Spawn("Inimigo_Vagante", p.At(5f, 7f));
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.Fight();

            p.Look(first.transform.position + Vector3.up * 1.2f, 0.15f);
            yield return p.Wait(0.5f);
            Debug.Log($"[Ícaro] Trailer: Disco {(p.Ability(AbilityType.Glaive) ? "lançado" : "falhou")}");

            // A câmera acompanha o disco de leve (o centro do grupo puxado para ele)
            for (float t = 0f; t < 3.2f; t += 0.1f)
            {
                HunterDisc disc = Object.FindAnyObjectByType<HunterDisc>();
                Vector3 center = p.At(0f, 8f) + Vector3.up * 1.2f;
                if (disc)
                    center = Vector3.Lerp(center, disc.transform.position, 0.45f);
                p.Look(center, 0.25f);
                yield return p.Wait(0.1f);
            }

            yield return p.Wait(1.2f);
        }

        // Mira no alvo e segura o gatilho por 'hold' segundos (a virada leva 'turn')
        static IEnumerator ShootAt(TrailerPlay p, GameObject target, float hold, float turn = 0.08f)
        {
            if (!target)
                yield break;
            p.Look(target, turn);
            yield return p.Wait(0.12f);
            p.Fire(true);
            yield return p.Wait(hold);
            p.Fire(false);
        }

        static GameObject Next(TrailerPlay p, float angle = 70f) => p.NearestAhead(angle) ?? p.NearestAlive();

        // Akimbos no Bairro Inclinado: Exploradores entre as casas e Mariposas no alto; ele avança de lado, desliza e
        // pula atirando com as duas
        static IEnumerator AkimbosBairro(TrailerPlay p)
        {
            p.Settle(35f);
            p.Teleport(p.At(0f, -10f), 0f, 3f);
            p.Weapon("Arma_IonAkimbos");
            p.Spawn("Inimigo_Vagante", p.At(-3f, 7f));
            p.Spawn("Inimigo_Vagante", p.At(3f, 10f));
            p.Spawn("Inimigo_Vagante", p.At(0f, 14f));
            p.Spawn("Inimigo_Zangao", p.At(-5f, 3f) + Vector3.up * 3f, 0.6f);
            p.Spawn("Inimigo_Zangao", p.At(5f, 5f) + Vector3.up * 3.5f, 0.6f);
            yield return p.Wait(1.2f);
            yield return p.StartRecording();
            p.Fight();

            p.RunTo(p.At(2f, -5f), false);
            yield return ShootAt(p, Next(p), 0.6f, 0.1f);
            p.Slide(0.5f);
            yield return ShootAt(p, Next(p), 0.6f, 0.07f);
            p.RunTo(p.At(-3f, -3f), false);
            p.Jump();
            yield return ShootAt(p, Next(p), 0.5f, 0.07f);
            yield return ShootAt(p, Next(p), 0.6f, 0.08f);
            p.Stop();
            yield return ShootAt(p, Next(p, 90f), 0.7f, 0.08f);
            yield return ShootAt(p, Next(p, 120f), 0.8f, 0.08f);
        }

        // Escopeta no Anel Partido: os Orbes vêm rolando; ele avança e estoura cada um de perto, com um dash no meio
        static IEnumerator ShotgunRing(TrailerPlay p)
        {
            p.Settle(35f);
            p.Teleport(p.At(0f, -10f), 0f, 3f);
            p.Weapon("Arma_Liberdade");
            p.Spawn("Inimigo_Cascudo", p.At(-3f, 8f), 0.1f);
            p.Spawn("Inimigo_Cascudo", p.At(2f, 10f), 0.1f);
            p.Spawn("Inimigo_Cascudo", p.At(4.5f, 7f), 0.1f);
            p.Spawn("Inimigo_Vagante", p.At(-2f, 15f), 0.25f);
            p.Spawn("Inimigo_Vagante", p.At(3f, 16f), 0.25f);
            yield return p.Wait(1.2f);
            yield return p.StartRecording();
            p.Fight();

            p.RunTo(p.At(0f, -4f), false);
            yield return p.Wait(0.3f);
            for (int i = 0; i < 3; i++)
                yield return ShootAt(p, p.NearestAlive(), 0.45f, 0.07f);
            p.RunTo(p.At(0f, 2f), false);
            yield return p.Wait(0.05f);
            p.Dash();
            yield return ShootAt(p, Next(p, 50f), 0.45f, 0.07f);
            yield return ShootAt(p, Next(p, 60f), 0.45f, 0.07f);
            p.Stop();
            yield return ShootAt(p, Next(p, 90f), 0.85f, 0.08f);
        }

        // Escopeta na Ponte Colossal, de frente para o portal: o Golem e os Exploradores; ele corre para o Golem
        // atirando de perto e desliza por baixo dos tiros
        static IEnumerator ShotgunBridge(TrailerPlay p)
        {
            p.Settle(45f, 8f, 12f, 22f, 0f);
            p.Teleport(p.At(0f, -10f), 0f, 3f);
            p.Weapon("Arma_Liberdade");
            GameObject golem = p.Spawn("Inimigo_Golem", p.At(0f, 9f), 0.15f);
            p.Spawn("Inimigo_Vagante", p.At(-6f, 13f), 0.25f);
            p.Spawn("Inimigo_Vagante", p.At(6f, 14f), 0.25f);
            p.Spawn("Inimigo_Zangao", p.At(-3f, 5f) + Vector3.up * 3f, 0.6f);
            yield return p.Wait(1.2f);
            yield return p.StartRecording();
            p.Fight();

            yield return ShootAt(p, Next(p, 40f), 0.45f, 0.1f);
            p.RunTo(p.At(0f, 4f));
            p.Look(golem, 0.1f);
            yield return p.Wait(0.4f);
            p.Slide(0.7f);
            yield return ShootAt(p, golem, 1.25f, 0.07f);
            p.Run(-90f, false);
            yield return ShootAt(p, Next(p, 70f), 0.45f, 0.07f);
            yield return ShootAt(p, Next(p, 90f), 0.45f, 0.07f);
            p.Stop();
            yield return ShootAt(p, Next(p, 120f), 0.85f, 0.08f);
        }

        // Akimbos no Cemitério de Anéis: Mariposas em volta e Exploradores na passarela; ele anda de lado atirando
        static IEnumerator AkimbosCemetery(TrailerPlay p)
        {
            p.Settle(45f, 5f, 10f, 16f);
            p.Teleport(p.At(0f, -8f), 0f, 3f);
            p.Weapon("Arma_IonAkimbos");
            p.Spawn("Inimigo_Zangao", p.At(-4f, 4f) + Vector3.up * 3f, 0.6f);
            p.Spawn("Inimigo_Zangao", p.At(4f, 6f) + Vector3.up * 4f, 0.6f);
            p.Spawn("Inimigo_Zangao", p.At(0f, 9f) + Vector3.up * 2.5f, 0.6f);
            p.Spawn("Inimigo_Vagante", p.At(-2f, 12f));
            p.Spawn("Inimigo_Vagante", p.At(3f, 14f));
            yield return p.Wait(1.2f);
            yield return p.StartRecording();
            p.Fight();

            p.Run(90f, false);
            for (int i = 0; i < 4; i++)
                yield return ShootAt(p, Next(p, 80f), 0.55f, 0.08f);
            p.Run(-90f, false);
            yield return ShootAt(p, Next(p, 80f), 0.6f, 0.08f);
            yield return ShootAt(p, Next(p, 100f), 0.6f, 0.08f);
            p.Stop();
            yield return p.Wait(0.4f);
        }

        // Depois da abertura: olha devagar para a fumaça da cápsula, passeia pela cratera e espera o mundo parar
        static IEnumerator Awakening(TrailerPlay p)
        {
            GameObject smoke = null;
            float best = float.MaxValue;
            Transform player = AbilityCombat.Player ? AbilityCombat.Player.transform : null;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "Fumaca" || !player)
                    continue;
                float d = (t.position - player.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    smoke = t.gameObject;
                }
            }

            Debug.Log($"[Ícaro] Trailer: fumaça {(smoke ? "achada" : "não achada")} a {Mathf.Sqrt(best):0.0} m.");
            yield return p.StartRecording();
            yield return p.Wait(0.8f);
            if (smoke)
                p.Look(smoke.transform.position + Vector3.up * 1.5f, 0.7f);
            yield return p.Wait(3.5f);
            p.LookYaw(-50f, 5f, 0.9f);
            yield return p.Wait(3f);
            if (smoke)
                p.Look(smoke.transform.position + Vector3.up * 2.5f, 0.8f);
            yield return p.Wait(12f);
        }

        // Entra na sala da âncora pelo lado de 'from' (mundo): começa 2 m fora do gatilho, olhando para o centro
        static RoomManager EnterRoom(TrailerPlay p, string roomName, Vector3 from, out Vector3 center, out float radius)
        {
            GameObject go = GameObject.Find(roomName);
            RoomManager room = go ? go.GetComponent<RoomManager>() : null;
            Collider trigger = go ? go.GetComponent<Collider>() : null;
            center = trigger ? TrailerPlay.Ground(trigger.bounds.center) : p.PlayerPosition;
            radius = trigger ? Mathf.Min(trigger.bounds.extents.x, trigger.bounds.extents.z) : 10f;
            Vector3 dir = from - center;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
            Vector3 feet = TrailerPlay.Ground(center + dir * (radius + 2f));
            p.TeleportFacing(feet, center);
            Debug.Log($"[Ícaro] Trailer: sala {roomName} {(room ? "achada" : "não achada")}, raio {radius:0.0}.");
            return room;
        }

        static GameObject RoomTarget(TrailerPlay p, RoomManager room)
        {
            if (room && room.Boss && room.Boss.CurrentHealth > 0f)
                return room.Boss.gameObject;
            GameObject best = null;
            float bestDistance = float.MaxValue;
            if (room)
            {
                foreach (GameObject enemy in room.AliveEnemies)
                {
                    if (!enemy)
                        continue;
                    float d = (enemy.transform.position - p.PlayerPosition).sqrMagnitude;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = enemy;
                    }
                }
            }

            return best;
        }

        // A regra: entra pela trilha da cratera, a sala começa, olha o domo subindo atrás e se vira para a luta
        static IEnumerator Rule(TrailerPlay p)
        {
            Vector3 spawn = p.PlayerPosition;
            RoomManager room = EnterRoom(p, "Arena_01_Clareira_da_Queda", spawn, out Vector3 center, out float radius);
            Vector3 entry = p.PlayerPosition;
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.RunTo(Vector3.Lerp(entry, center, 0.45f), false);
            yield return p.Wait(1.6f);
            p.Stop();
            // O domo subindo atrás
            p.Look(entry + Vector3.up * 7f, 0.35f);
            yield return p.Wait(2f);
            p.Look(center + Vector3.up * 1.5f, 0.3f);
            yield return p.Wait(1.5f);
            for (int i = 0; i < 4; i++)
            {
                GameObject target = RoomTarget(p, room);
                if (target)
                    yield return ShootAt(p, target, 0.6f, 0.12f);
                else
                    yield return p.Wait(0.7f);
            }
        }

        // Ameaça: entra na Clareira de Anéis pelo lado da entrada; o Pé-de-Musgo surge do outro lado; ele recua
        // olhando para o chefe e atira
        static IEnumerator Threat(TrailerPlay p)
        {
            GameObject go = GameObject.Find("Arena_08_Clareira_de_Anéis");
            RoomManager boss = go ? go.GetComponent<RoomManager>() : null;
            Vector3 from = boss && boss.BossPoint
                ? boss.BossPoint.position + boss.BossPoint.forward * 200f
                : p.PlayerPosition;
            RoomManager room = EnterRoom(p, "Arena_08_Clareira_de_Anéis", from, out Vector3 center, out float radius);
            Vector3 entry = p.PlayerPosition;
            yield return p.Wait(0.3f);
            yield return p.StartRecording();
            p.RunTo(Vector3.Lerp(entry, center, 0.4f), false);
            yield return p.Wait(1.5f);
            p.Stop();
            for (float t = 0f; t < 18f; t += 0.25f)
            {
                GameObject target = RoomTarget(p, room);
                if (target)
                {
                    p.Look(target.transform.position + Vector3.up * 2.5f, 0.25f);
                    p.Fire(t > 4f && Mathf.Repeat(t, 2f) < 1.2f);
                }
                else
                    p.Look(center + Vector3.up * 3f, 0.4f);

                yield return p.Wait(0.25f);
            }

            p.Fire(false);
        }

        public static TrailerShot Find(string id) => All.Find(s => s.Id == id);
    }
}
