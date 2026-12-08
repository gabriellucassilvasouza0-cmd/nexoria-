# Nexoria

RPG de fantasia 3D original, PC + Android. Desenvolvimento por fases testáveis — ver `docs/ROADMAP.md`.

## Onde está o jogo hoje (Godot)
O jogo foi portado para **Godot 4.7.2 .NET (C#, net9.0, renderer Mobile)**. A versão que roda é a da pasta `Godot/`; as seções "Fase" e "Como usar" mais abaixo descrevem a primeira versão em Unity e estão **desatualizadas**.

| Pasta | O que é |
|---|---|
| `Godot/` | Projeto Godot: cenas, `src/` (jogo, visual, UI, mundo) e `export_presets.cfg` (Windows e Android) |
| `Assets/_Nexoria/Scripts/Core` | Regras do jogo em C# puro (sem engine), compartilhadas com o Godot e testadas |
| `Assets/_Nexoria/Resources/Localization` | Textos em 32 idiomas |
| `Server/` | Servidor de contas e jogo em rede (C# puro) |
| `tests/` | Testes do Core e do servidor (`bash tests/run-tests.sh`) |
| `tools/` | Prévia web antiga, scripts de idiomas e testes de carga |
| `docs/` | Roadmap, arquitetura, GDDs e `GODOT.md` |

**APK:** o workflow `.github/workflows/android.yml` compila o APK arm64 no GitHub Actions e o publica em *Releases*. O APK não pode ser gerado no ambiente local do Claude por limite de rede, só no Actions.

**Não versionar:** chaves de assinatura, `.env`, tokens, senhas, `export_credentials.cfg`, builds (`out/`, `.godot/`, `bin/`, `obj/`). O `.gitignore` já bloqueia esses itens.

**Não verificado:** o desempenho real no celular (FPS) nunca foi medido em aparelho; o `.exe` do Windows nunca foi executado no Windows. Bugs e travamentos no celular ainda estão em correção.

## Estado (histórico da versão Unity)
- Fase 1: arquitetura, plano e `Nexoria.Core` (regras puras, testadas).
- Fase 2: combate no Core (testado) + scripts de Gameplay (movimento, câmera, inimigos, Boss com Fúria, HUD, toque). **Não rodei na Unity.**
- Fase 3: raças com passivas, evolução por joias, atributos manuais, inventário de 100 slots, equipamentos +1..+10, poções, XP, loot e missões no Core (testados), com menus na Unity. **Não rodei na Unity.**
- Fase 4: mundo contínuo (Reino Humano + Elficardia a pé), regiões com mensagem na tela, mapa, vilas sem PvP, 6 masmorras (3 por vila), inimigos demoníacos e Boss de campo. Regras testadas no Core. **Não rodei na Unity; dá para jogar na prévia web.**
- Ainda **não há projeto Unity gerado**: eu não consigo abrir a Unity para validar `ProjectSettings` e `Packages`, então não os inventei.

## Como usar
1. Unity Hub → novo projeto **Unity 6.3 LTS**, template 3D (URP). Nome: `Nexoria`.
2. Copie a pasta `Assets/_Nexoria` deste pacote para `Assets/` do projeto.
3. Abra o projeto: o assembly `Nexoria.Core` compila sozinho (sem dependência da Unity).
4. **Ao atualizar para uma fase nova, apague a pasta `Assets/_Nexoria` antiga antes de copiar a nova.** Arquivos que saíram (ex.: `Gameplay/ArenaBootstrap.cs` da Fase 2, que foi para `App/`) causariam erro de compilação se ficassem.

## Rodar o protótipo
Requisitos no projeto Unity: pacotes **Input System** e **Unity UI (uGUI)** (o uGUI já vem no template) e *Project Settings → Player → Active Input Handling* = **Input System Package** (ou Both). Se a Unity perguntar para reiniciar, aceite.
1. Menu **Nexoria → Criar cena do protótipo** (cria e salva `Scenes/Prototype_Arena.unity`). **Rode de novo sempre que atualizar a pasta `_Nexoria`**, porque a cena guarda referências aos scripts.
2. Aperte **Play**. A arena é montada por código (primitivas, sem assets). Ao entrar aparece a sua raça sorteada.
3. PC: WASD mover, mouse olhar, clique atacar (combo de 3), Espaço esquivar, Shift/botão direito bloquear (parry no início), Esc solta o cursor. **Tab** menu, **I** inventário, **C** personagem, **V** evolução, **J** missões, **M** mapa, **F** entrar/sair de masmorra.
4. Android: File → Build Settings → Android, adicione a cena, ligue **Development Build** e rode no celular. Joystick = metade esquerda; câmera = metade direita; botões ATAQUE/ESQUIVA/BLOQ.; **MENU** e **MAPA** no alto à direita; o botão de ação aparece perto das masmorras.
5. Atalhos de teste (só Editor/Development Build): F5 +1 nível, F6 +25 joias, F7 +100 rubis, F8 +5.000 ouro e materiais, F9 arma lendária.

### Checklist da Fase 3 (o que eu preciso que você confirme)
- [ ] A tela da raça aparece e o botão Começar fecha.
- [ ] Matar inimigos dá XP/ouro; ao subir de nível aparece o aviso e os pontos livres.
- [ ] No menu Personagem os botões +1/+5 distribuem pontos e os números mudam.
- [ ] No Inventário dá para equipar armadura/manto/arco/cajado, usar poção, organizar e descartar.
- [ ] Arco e cajado acertam à distância; cajado gasta mana.
- [ ] Missões: aceitar, os inimigos aparecem no círculo dourado em levas, a recompensa chega sozinha.
- [ ] Evolução: com F6, o botão Evoluir gasta joias e as passivas sobem.
- [ ] Boss: ao morrer de vez, chega o baú (rubi e às vezes poção/item).
- [ ] No Android: menus respondem ao toque e o texto é legível.

### Checklist da Fase 4
- [ ] Ao sair da vila aparece "Campos de Valtena" com o nível recomendado e "PvP ativo".
- [ ] Andando para o norte pela estrada, passa pelo arco de pedra e aparece "Elficardia" (sem portal, sem tela de carregamento).
- [ ] Mapa (M): regiões, vilas e níveis; masmorras aparecem depois de chegar perto da entrada.
- [ ] Masmorra (F na entrada): portas abrem quando a área é limpa; o Boss só acorda depois; ao derrotá-lo, volta em 3 min e manda você ao início.
- [ ] Inimigos roxos (demoníacos) são mais fortes, às vezes dão rubi; se sua raça for Demônio eles não atacam, se for Anjo eles fogem (F7 e a troca de raça ajudam a testar).

## Prévia web (para ver o jogo sem a Unity)
`tools/preview/build.sh` exporta os dados do Core, confere as regras em JavaScript contra o Core e monta a página em `build/preview` (precisa de Mono e Node). A prévia é publicada como página no Claude. Ela é uma maquete jogável para opinar sobre o design, **não é o jogo final**.

## Testes (fora da Unity)
```
./tests/run-tests.sh      # precisa de Mono (mcs + mono)
```
Compila os **mesmos** arquivos de `Assets/_Nexoria/Scripts/Core` e roda as verificações (regras, combate, IA, Boss).
```
./tests/check-gameplay.sh   # sintaxe/tipos de Gameplay/UI/App contra stubs (NÃO é a Unity), camadas e chaves de idioma
```

## Documentos
- `docs/ARCHITECTURE.md` — arquitetura, multiplayer, offline, segurança, desempenho
- `docs/FREE_TOOLS_AND_LIMITS.md` — ferramentas gratuitas e limites reais
- `docs/DECISIONS_PENDING.md` — decisões que tomei por padrão
- `docs/ROADMAP.md` — fases e critérios de aceite
