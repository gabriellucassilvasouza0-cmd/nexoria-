# Fase 8 — idiomas, otimização e teste privado

## 1. Idiomas (seção 32 do prompt)

**32 idiomas** = português do Brasil (original) + os 31 mais falados (falantes totais, L1 + L2), lista em
`Assets/_Nexoria/Scripts/Core/Languages.cs`:

en · zh-Hans · hi · es · ar · fr · bn · pt-BR · id · ur · ru · de · ja · pcm · mr · vi · te · sw · ha · tr · pnb · tl · ta · zh-Hant · fa · ko · am · th · jv · it · gu · kn

Critério: ranking de falantes totais do Ethnologue. Ajustes de produto: o chinês entra como Simplificado e Tradicional
(escritas diferentes para leitores diferentes) e o Pidgin nigeriano (pcm) aparece porque tem dezenas de milhões de falantes
de segunda língua. A lista é dado (Languages.cs): trocar um idioma não exige mexer em código de tela.

### Como funciona
- Nenhum texto de tela no código: tudo vem de chaves (`pt-BR` é a fonte). `tests/check-gameplay.sh` falha se uma chave usada não existir.
- Fallback por texto: idioma escolhido → inglês → português. Uma tradução faltando nunca vira tela vazia.
- Escolha: sistema do aparelho na primeira vez; troca manual na ficha (C). Fica salva (`nx.lang`).
- RTL (ar, ur, fa, pnb): a prévia vira `dir=rtl`; números e botões “+1/+5” ficam isolados em LTR.
- Fontes: Noto por idioma (escritas árabe, devanágari, bengali, tâmil, télugo, guzerate, canarim, etíope, tailandês, CJK).

### Fluxo de tradução (revisável — o prompt pede)
`tools/i18n/`:
- `i18n.py source` gera `source.txt` (685 textos numerados, `N|texto`).
- `tr/<idioma>.txt` = uma linha por texto, mesmo número. Qualquer pessoa revisa num editor comum.
- `i18n.py apply <idioma> <arquivo>` grava; `i18n.py check` confere cobertura, chaves órfãs e placeholders `{0}`.
- O build da prévia aplica tudo e gera `data/lang/<idioma>.json`.

Estado medido: **31/31 idiomas com 100% dos textos, 0 placeholders quebrados.**

### O que é honesto dizer sobre a qualidade
- As traduções foram escritas por IA (o servidor de modelos de tradução livre estava bloqueado neste ambiente; zh-Hant saiu do
  zh-Hans pelo OpenCC e foi corrigido à mão). **Nenhuma foi revisada por falante nativo.** O texto 684 avisa isso dentro do jogo.
- Qualidade esperada: boa em en/es/fr/de/it/ru/ja/ko/zh/pt; aceitável nas outras; idiomas com menos material (pcm, ha, jv, pnb, am)
  precisam de revisão antes de lançar.
- Nomes de itens lendários ficam em inglês por decisão (Super Fire Sword etc.).

### Limite na Unity (não testado — sem Unity aqui)
- Árabe/urdu/persa/punjabi precisam de *shaping* (ligar letras) e RTL: TextMeshPro sozinho não faz. Solução gratuita: **RTLTMPro** (MIT).
- Escritas índicas (hi, bn, mr, te, ta, gu, kn) precisam de *shaping* complexo: TMP padrão não monta conjuntos de consoantes direito.
  Opções: Unity 6 com o novo sistema de texto + HarfBuzz quando disponível, ou fontes pré-renderizadas por frase. **Decisão pendente.**
- Cada escrita precisa de um Font Asset (Noto, licença OFL) como fallback do TMP.

## 2. Otimização (medida, não estimada)

Carga: `node tools/loadtest/load.mjs 50,100,200 20` — servidor real (Mono) + robôs **no mesmo computador** (2 núcleos Xeon 2,3 GHz).
O servidor agora registra o tempo de cada fase do passo (`phaseMs` em METRICS), e o teste de carga mostra isso.

### Gargalo encontrado
200 jogadores: passo médio **102,8 ms** (orçamento de 20 Hz = 50 ms), fotos caindo para 4,85/s. Por fase:
simulação < 2 ms; **envio 100,9 ms**. Causa: cada mensagem acordava a thread de escrita daquela conexão (troca de thread por mensagem)
e cada mensagem virava um `write` e um pacote TCP próprio.

### Correção
- Durante o passo, as mensagens só entram na fila; no fim do passo cada conexão é acordada **uma vez**.
- A thread de escrita junta tudo que está na fila num único `write`. Os quadros WebSocket são os mesmos (cliente não mudou).

| jogadores | passo médio antes | depois | p95 depois | fotos/s por jogador | desconectados |
|---|---|---|---|---|---|
| 50  | 2,25 ms | 2,30 ms | 5,5 ms | 10 | 0 |
| 100 | 9,43 ms | 7,39 ms | 12,2 ms | 10 | 0 |
| 200 | 102,8 ms | **32,6 ms** | **45,1 ms** | **10** | 0 |

Limite atual honesto: ~200 jogadores por processo nesta máquina, com os robôs dividindo a CPU. A parte que sobrou (envio ≈ 29 ms)
é montar o texto das fotos; próximo passo se precisar: formato binário ou grade espacial. Não fiz porque ainda não é gargalo.

### Testes que estavam instáveis (corrigidos com causa encontrada)
- `e2e-fase5b` falhava ~1 em 6: (1) a checagem do Orc Gigante lia a vida em % arredondada para cima — 1–2 golpes num Boss enorme
  ainda mostram 100%. Agora confere os eventos de dano reais. (2) O robô de caça atacava a cada 50 ms e o anti-macro do servidor
  o desconectava **corretamente**. O robô agora ataca a cada 350 ms. O jogo estava certo; os testes estavam errados.

### Qualidade gráfica (Unity)
Novo nesta fase: `Core/GraphicsPresets.cs` (valores, testados: 6 verificações) + `App/GraphicsQuality.cs` (aplica com a API embutida:
fps alvo, sombras, distância de sombra, MSAA, LOD, luzes por pixel, distância de desenho da câmera; salva em `nx.gfx`).

| nível | fps | sombras | dist. sombra | desenho | MSAA |
|---|---|---|---|---|---|
| Baixo (padrão celular) | 30 | não | — | 120 m | não |
| Médio (padrão PC) | 60 | sim | 35 m | 200 m | 2× |
| Alto | 60 | sim | 70 m | 300 m | 4× |

**Compila contra os stubs; nunca rodou em Unity nem foi medido em aparelho.** Falta o botão na tela de opções da Unity
(`GraphicsQuality.Cycle()` + texto `gfx.*`, já traduzido nos 32 idiomas). Escala de resolução fica para quando o pipeline
(Built-in ou URP) for decidido no editor.

## 3. Teste privado
Não dá para fazer sem pessoas reais. O que está pronto para ele:
- Servidor com contas, save em arquivo, painel do criador, logs de anti-cheat e admin.
- Checklist sugerido: 5–10 pessoas, 1 semana; medir travamentos, desconexões, saldo de ouro por hora, tempo até o nível 10,
  textos errados por idioma (pedir 1 falante nativo por idioma prioritário).

## 4. Pendências reais
- Rodar o projeto na Unity (nunca foi aberto em Unity aqui) e criar as telas Unity dos sistemas novos (estilos, voo, masmorra online, idiomas).
- Revisão nativa das traduções.
- Shaping de árabe/índicas na Unity (decisão acima).
- Teste privado com pessoas.
