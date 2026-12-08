# Nexoria — Arquitetura técnica (Fase 1)

Status: plano + núcleo de regras testado. **Nada de jogo jogável existe ainda** (isso começa na Fase 2, dentro do Unity).

## 1. Princípios
1. **Regras do jogo fora da Unity.** Tudo que decide resultado (sorteio de raça, XP, atributos, evolução racial, troca de raça, custos) vive em `Nexoria.Core`: C# puro, sem `UnityEngine`. O mesmo código roda no cliente (modo offline), no servidor (modo online) e nos testes.
2. **Servidor decide.** Dados críticos (inventário, ouro, rubis, XP, drops, mercado) só mudam por regra validada no servidor. O cliente envia intenções, nunca resultados.
3. **Tudo configurável por dados.** Raças, custos, drops, raridades, receitas e eventos vêm de arquivos de configuração (`Data/Config`), não de números espalhados no código.
4. **Serviços trocáveis.** O jogo fala com interfaces (`IAccountService`, `IWorldService`, `IMarketService`, `ISaveService`). Trocar o provedor não reescreve o jogo.

## 2. Camadas

```
Assets/_Nexoria/Scripts
├── Core/         Regras puras (sem Unity): raças, atributos, combate, IA, itens, inventário,
│                 equipamentos, poções, XP, loot, missões, PlayerState, localização. tests/run-tests.sh
├── Gameplay/     MonoBehaviours: entrada, jogador, câmera, inimigos, Boss, spawner de missões, HUD
├── UI/           Menus uGUI criados por código (personagem, inventário, evolução, missões, raça)
├── App/          Montagem da cena (ArenaBootstrap) e atalhos de teste (só Development Build)
├── Editor/       Menu "Nexoria → Criar cena do protótipo"
├── Networking/   Cliente de rede, sincronização, adaptadores de backend (Fase 5)
└── Tools/        Validadores de dados e localização (Fase 8)
Resources/Localization  pt-BR.txt (base); os outros 31 idiomas na Fase 8
Data/Config       Dados de raças, itens, receitas, missões e eventos (migração dos catálogos do Core)
```

Dependências entre assemblies (cada pasta tem um `.asmdef`): **Core ← Gameplay ← UI ← App ← Editor**.

Fora da Unity: `tools/preview` monta uma prévia web (Three.js) a partir de dados **exportados do Core** (`ExportPreviewData.cs`) e confere as regras portadas (`check-rules.mjs`). O mundo (`WorldMap`) é a mesma fonte para a Unity, a prévia e, no futuro, o servidor.
Nenhuma camada aponta para cima; `tests/check-gameplay.sh` confere isso.

`Core` tem `Nexoria.Core.asmdef` com `noEngineReferences: true` para impedir que alguém use Unity ali por engano.

## 3. Multiplayer e servidores

**Decisão-chave (verificada na documentação do Nakama):** o runtime de servidor do Nakama aceita **Go, Lua e TypeScript/JavaScript**, não C#. Se o backend fosse Nakama, as regras teriam de ser reescritas em outra linguagem e mantidas em duplicidade com o `Core` — risco real de divergência (cliente diz uma coisa, servidor outra).

Por isso a arquitetura-alvo é:

| Parte | Escolha | Motivo |
|---|---|---|
| Contas, inventário, ouro/rubis, mercado, rankings, painel do criador | **`Nexoria.Server` em .NET** (serviço HTTP/WebSocket) usando `Nexoria.Core` + PostgreSQL | Mesmas regras do cliente, uma linguagem só |
| Mundo em tempo real (movimento, combate, inimigos, Bosses) | **Unity Dedicated Server** com Netcode for GameObjects (alternativa: Mirror/Fish-Net) | Reaproveita cenas, colisão e IA |
| Plano B para contas/mercado/ranking | Nakama (Apache-2.0, auto-hospedado) atrás das mesmas interfaces | Só se o servidor .NET se mostrar caro de manter |

A escolha do netcode para o mundo em tempo real **não está fechada**: será decidida na Fase 5 com um teste de carga real (ver §6). Não há hoje nenhuma medição de quantos jogadores cabem no hardware gratuito.

### Regiões
O prompt pede servidores na América, Europa, Ásia, África e Oceania compartilhando o mesmo mundo, economia e eventos. Isso **não é viável de graça**. Plano realista:
- **Lançamento:** um mundo, uma região (a mais barata/gratuita disponível), com limite de jogadores e acesso controlado.
- **Arquitetura pronta para depois:** `ServerRegion` já faz parte do modelo de dados e do protocolo; a economia fica em um banco central único, e regiões extras entram como "portões" de tempo real quando houver verba autorizada por você.

## 4. Modo offline e sincronização
- Save local em arquivo com **versão + hash + assinatura (HMAC)**; a chave **não** fica no cliente em texto claro, então isso só dificulta edição casual — **não impede** um jogador determinado. Segurança real é a validação no servidor.
- Offline usa o mesmo `Core` com RNG local.
- **Sincronizar offline → online não é "confiar no arquivo".** O servidor recebe o *log de eventos* (XP ganho, itens, ouro) e aplica **tetos por tempo offline**, checagem de coerência (nível × XP × atributos) e marca itens vindos do offline. Itens/ouro de alto valor (lendárias, joias de evento, rubis) **não sincronizam** automaticamente do offline.
- Limite honesto: um save offline adulterado dentro dos tetos passará. Os tetos existem para limitar o dano, não para eliminar a fraude.

## 5. Segurança e anti-cheat (camadas)
1. Servidor autoritativo para movimento (validação de velocidade/teleporte), dano, drops, XP, economia.
2. Login por token verificado **no servidor** (Google Play Games v2: o cliente obtém um *server auth code* e o backend troca por credenciais; Facebook idem). Nenhum segredo/token no cliente ou no repositório.
3. Rate limit e *idempotency keys* em compras/trocas/mercado (anti-duplicação).
4. Auditoria: toda mudança de inventário/ouro/rubis gera registro.
5. Banimento automático só com detecção de alta confiança; o restante vai para fila de revisão no painel.
6. **Painel do criador:** autorização por ID de conta guardado na configuração do servidor (lista de permissão), nunca por nome/e-mail enviado pelo cliente. Poderes executados e registrados no servidor.

## 6. Desempenho (PC e Android)
- Perfis de qualidade: Fraco / Médio / Forte / PC (resolução, sombras, partículas, distância de LOD, FPS).
- **FPS padrão conservador: 30** (jogador pode subir).
- LOD, culling, *object pooling* (inimigos, VFX, projéteis), atlas de texturas, animações compartilhadas, streaming de regiões (Addressables).
- Métricas-alvo e orçamento por tela serão definidos no protótipo da Fase 2 com medição em um Android real de entrada. Hoje não existe número medido.

## 7. Dados e localização
- 32 idiomas: tabela de chaves + um arquivo por idioma em `Resources/Localization/<idioma>.txt`, formato `chave = texto` (editável em qualquer editor). Tradução automática só como rascunho, marcada como "não revisada".
- Nenhum texto importante fixo no código: o código usa `Loc.T("chave")`. Já há validação: os testes do Core exigem nomes de todos os itens, raças, atributos e missões, e `check-gameplay.sh` exige toda chave usada no código. Chave ausente aparece no jogo como a própria chave, para ser fácil de achar.

## 8. Limites assumidos hoje
Ver `FREE_TOOLS_AND_LIMITS.md` e `DECISIONS_PENDING.md`.
