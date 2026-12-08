# GDD curto — Fase 7: offline, save local e sincronização segura

## Fantasia
Jogar sem internet (ônibus, sinal ruim) e não perder nada ao voltar — sem virar porta para trapaça.

## Regras
- Offline puro (prévia/APK sem conta): o personagem salva sozinho no aparelho a cada 15 s e ao sair; ao abrir, continua.
- Com conta: no online, "Baixar personagem para jogar offline" entrega uma base assinada pelo servidor (HMAC-SHA256 com segredo em dados/segredo.key).
  Na tela de login aparece "Jogar offline". Ao entrar online de novo, o progresso é enviado e validado.
- Validação (OfflineSync no Core) — "gastos sempre aceitos, ganhos limitados":
  - Aplica só a DIFERENÇA entre a base e o save offline, por cima do personagem atual (progresso online feito depois não se perde).
  - Tempo considerado = menor entre o informado e o tempo real desde a baixa (máx. 12 h por sincronização).
  - XP e ouro: até 6 Bosses do seu nível (+5) por hora. Rubis: 5/h. Joias 40/h, materiais 200/h, poções 20/h,
    equipamento Comum/Incomum 10/h, Raro/Épico 2/h, Lendário/Mítico: nunca pelo offline.
  - Evolução racial refeita com as regras reais (gasta joias). Atributos: aceitos se válidos e sem tirar pontos.
  - Troca de raça offline não vale (sorteio e rubis só no servidor). Missões: até 6 conclusões/h. Mapa descoberto: soma.
  - Cada base vale uma vez (anti-replay); base de outra conta ou alterada é recusada.

## Limites honestos
- Offline não é confiável por natureza: os limites cortam abuso grosseiro, mas quem jogar offline rápido demais perde parte do ganho.
- A loja de teste grátis existe só no offline e seus itens não passam na sincronização (raros/lendários limitados ou recusados).
- A Unity ainda não grava o save local em arquivo (o Core já tem SaveCodec e OfflineSync; falta o MonoBehaviour com persistentDataPath).
