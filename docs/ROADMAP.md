# Nexoria — Plano de implementação

Regra do prompt: **não avançar até a etapa atual funcionar.** Cada fase tem critério de aceite verificável.

| Fase | Entrega | Aceite (como saber que funciona) | Estado |
|---|---|---|---|
| 1 | Arquitetura, pastas, plano, limites, núcleo de regras | `tests/run-tests.sh` passa; docs revisados por você | **Feita (núcleo testado; Unity ainda não aberto)** |
| 2 | Protótipo: movimento, câmera, combate básico, inimigos, 1º Boss, UI | Rodar no Editor e num Android real a 30 FPS estáveis; combate vence/perde o Boss | **Código escrito; lógica testada; NÃO testado na Unity (aguarda você)** |
| 3 | Raças, evolução, atributos, inventário, equipamentos, XP, missões | Ligar o `Core` à UI; fluxo "nascer → lutar → subir de nível → distribuir pontos → evoluir com joias" | **Código escrito; fluxo de aceite testado no Core; NÃO testado na Unity (aguarda você)** |
| 4 | Reino Humano, vilas, masmorras, Elficardia, regiões, inimigos e Bosses | Caminhar de um reino ao outro sem portal; mensagem de região; mapa | **Código escrito; regras testadas no Core; jogável na prévia web; NÃO testado na Unity** |
| 5 | Login, servidor, cross-play, grupos, PvP, mercado, eventos | Dois dispositivos (PC + Android) na mesma conta; teste de carga medido | — |
| 6 | Super evolução, supremes, crafting, guildas, rankings, painel, anti-cheat | Painel só funciona na conta do criador (teste negativo com outra conta) | — |
| 7 | Offline completo e sincronização segura | Save adulterado é rejeitado/limitado na sincronização | — |
| 8 | 32 idiomas, otimização, teste privado | Validador de localização sem chaves faltando; perfis de qualidade medidos | — |

## Primeiro teste privado (escopo menor)
Reino Humano, 1 vila, inimigos, 1º Boss, combate, raça, evolução e inventário — depois da Fase 4 (a vila entra na Fase 4; o resto já existe desde a Fase 3).

## Prévia web (desde a Fase 4)
Como o criador ainda não tem a Unity instalada, existe uma **prévia jogável no navegador** (`tools/preview`), publicada como página no Claude.
Ela usa os dados exportados do Core e regras portadas para JavaScript, conferidas automaticamente contra o Core (`check-rules.mjs`).
**Ela não substitui a Unity:** serve para ver o jogo e opinar sobre design.

## Aviso antes da Fase 5
As Fases 2, 3 e 4 ainda não rodaram dentro da Unity. A Fase 5 (login, servidor, cross-play) depende do projeto Unity funcionando de verdade.
**Recomendação:** instalar a Unity 6.3 LTS (gratuita no plano Personal) e validar o protótipo antes de começar a Fase 5.

## O que a Fase 4 deixou para as próximas
- Grupos de 1 a 8, modo de loot e PvP opcional nas masmorras: a regra está no Core (`DungeonRun`); o multiplayer entra na Fase 5.
- Proteção de 15 minutos após derrota em PvP: a constante existe; o PvP entra na Fase 5.
- História e objetivos das missões principais de Elficardia: dependem do criador.
- Mais regiões até o nível 250 (Reino Humano) e 500 (Elficardia), mais vilas e inimigos: conteúdo contínuo.
- Arte final (modelos, terreno, efeitos): o cenário atual é feito de primitivas.

## O que a Fase 3 deixou para as próximas
- **Baú privado e lojas (venda ao NPC):** a lógica existe e está testada; as telas entram com as vilas (Fase 4).
- **Inimigos demoníacos** (1 em 10, rubis, regras de Anjo/Demônio): Fase 4, junto com os inimigos dos reinos.
- **Troca e doação de itens entre jogadores, mercado:** Fase 5.
- **Habilidades, supremes e super evolução:** Fase 6. A evolução já marca quando ficam liberadas (etapas 5 e 10).
- **Salvar o progresso:** Fase 7. Hoje o personagem recomeça a cada Play.

## Próximo passo concreto
1. Jogar a prévia web e dizer o que mudar no design.
2. Instalar a Unity, rodar **Nexoria → Criar cena do protótipo** e testar (checklist no README).
3. Me mandar os erros do Console e o que estranhou. Eu corrijo antes da Fase 5.
4. **Eu não consigo executar a Unity aqui**; valido com testes a lógica pura e a prévia web num navegador sem tela.


## Fase 5A — servidor e conta online (04/12/2026)
Feito e testado: servidor autoritativo em C# (Core compartilhado), HTTP + WebSocket próprios, contas com PBKDF2-SHA256, sessões por token (só hash no disco), limite de tentativas, uma sessão por conta (o novo aparelho derruba o antigo), mundo com inimigos/combate/XP/ouro/itens decididos pelo servidor, ações de menu pelo servidor, chat, salvamento automático e no desligamento, cliente web online (login, outros jogadores, reconciliação de posição), celular em pé e deitado.
Testes: Core 297/0 · servidor 37/0 · ponta a ponta 26/0 · prévia x Core 152/0 · navegador PC + celular na mesma conta OK.
Carga (build/loadtest-result.json): 50 jog. passo 2,7 ms; 100 jog. 10,1 ms; 150 jog. 28 ms; 200 jog. saturou a máquina de 2 núcleos (robôs no mesmo PC).
Comandos: ./Server/build.sh · ./Server/run-server-tests.sh · node tools/loadtest/e2e.mjs · node tools/loadtest/load.mjs 50,100,150,200 30
Não feito ainda (5B): grupos, PvP, mercado, eventos, masmorras e missões online, Google/Facebook, cliente Unity online.


## Fase 5 — parte 2 (grupos, PvP, mercado, evento)
Feito e testado: regras no Core (Social.cs) + servidor + abas Grupo e Mercado no cliente online, Orc Gigante com 2 Fúrias.
Testes: Core 329/0 · servidor 37/0 · ponta a ponta 26/0 · ponta a ponta Fase 5b 18/0 · navegador (grupo e mercado) OK.
Falta para fechar a Fase 5 por completo: masmorras e missões no modo online (instância por grupo).

## Fase 7 — offline, save local e sincronização segura
Feito e testado: save local automático (prévia), baixar personagem assinado, modo offline na página do servidor, sincronização validada (OfflineSync).
Testes: Core 338/0 · prévia x Core 156/0 · ponta a ponta Fase 7 5/0 · navegador (continuar save e ciclo baixar→offline→sincronizar) OK.
Pendente: gravação em arquivo na Unity; masmorras/missões online (Fase 5); Fase 6 inteira; Fase 8.

## Fase 6 — super evolução, supremes, crafting, guildas, rankings, painel e anti-cheat
Feito e testado: Core (Phase6.cs) + servidor + telas (Criar, Guilda, Rankings, Painel; Suprema G / Super evolução H e botões no celular; conquistas na ficha).
- Super evolução na etapa 10 (30 s, recarga 3 min, 40 de mana): Humano +70% em tudo; cada raça com bônus próprio; Dragão voa (visual) durante a forma.
- Suprema por raça na etapa 5 (dano em área, mana e recarga).
- Crafting: 11 receitas configuráveis (nunca falha). Guildas: nome, símbolo, cor, até 30 membros, salvas em dados/guildas.json.
- Rankings: nível, PvP, Bosses, riqueza e evolução (todas as contas). Conquistas: 9.
- Painel do criador: só contas em dados/admins.txt; doar item/ouro, expulsar, banir/desbanir, aviso global, evento agora, respawn do evento, ir até jogador; tudo em dados/admin.log.
- Anti-cheat: tudo decidido no servidor; macro de ataque (>100 ações impossíveis em 10 s) desconecta e registra em dados/anticheat.log.
Testes: Core 366/0 · ponta a ponta Fase 6 13/0 · navegador OK.
Fase 7 (complemento): save em arquivo na Unity (LocalSave.cs, persistentDataPath, a cada 15 s / ao minimizar / ao fechar).

## Fase 5B — masmorras e missões online (concluída)
Feito e testado ponta a ponta (servidor real + bots + navegador):
- Instância por grupo (ou sozinho), portas por área, sala do Boss, Boss volta em 3 min e reinicia a instância.
- Saque dividir/disputar e PvP opcional do grupo dentro da masmorra.
- Missões online pela NPC da vila (servidor confere), inimigos só do dono, espalhados pela região.
Testes: e2e-fase5c 27/0 (rodado 3x seguidas) · e2e-fase5c-boss 7/0 (grupo de 4 limpa a masmorra e mata o Boss) · navegador OK.

## Fase 6B — estilos de luta, supremes de arma/estilo e voo (concluída)
Feito e testado: 8 estilos (5 do prompt + Demoníaco, Angelical e Punho Rúnico original), mestres nas vilas, pergaminhos de Boss,
10 supremes de arma + 8 de estilo, voo real do Dragão com limite de stamina, painel com XP e troca de raça.
Testes: Core 402/0 · prévia x Core 174/0 · e2e-fase6b 24/0 (2x) · navegador OK (estilos, suprema, voo, celular).

## Fase 8 — idiomas, otimização e teste privado (parcial: o que dá sem Unity e sem pessoas)
Feito e testado: 32 idiomas (31 traduções + pt-BR), 688 textos, 100% de cobertura, 0 placeholders quebrados; RTL (ar, ur, fa, pnb)
e fontes Noto na prévia; troca na ficha. Servidor: gargalo medido no envio e corrigido (200 jogadores: passo 102,8 → 32,6 ms, p95 45 ms,
fotos de volta a 10/s). Níveis gráficos Baixo/Médio/Alto (Core testado; App só compilado). Testes instáveis corrigidos pela causa.
Pendente: revisão nativa das traduções; shaping árabe/índico na Unity; botão gráfico na tela Unity; teste privado com pessoas.
Detalhes: docs/GDD_FASE8.md.

## Porte Godot 4 .NET (pasta Godot/)
Feito: jogo offline completo portado (mundo, combate, poderes, inimigos, Bosses, missões, masmorras, HUD,
7 menus, toque, save, gráficos, 32 idiomas com RTL), Core compartilhado sem cópia. Compila contra stubs.
Pendente: abrir e jogar no Godot real (não testado), cliente online (WebSocketPeer), predefinições de exportação.
