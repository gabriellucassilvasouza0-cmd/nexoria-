# GDD curto — Fase 5 (parte 2): grupos, PvP, mercado e evento

## Grupos
- Fantasia: caçar e entrar em masmorras com amigos (1 a 8).
- Regras: só o líder convida, expulsa e escolhe saque (dividir/disputar) e PvP da masmorra; líder sai → próximo assume; grupo de 1 acaba; sair do jogo = sair do grupo.
- Aceitação: 8 no máximo; convite por nome de jogador online; aliado não toma dano de aliado.

## PvP (seção 27)
- Livre fora das vilas (os dois precisam estar fora), desligado na vila, opcional em masmorra (grupo decide), aliados nunca.
- Derrota: 15 min de proteção; atacar alguém cancela a própria proteção.
- Vencedor: ouro criado pelo sistema = 20 + 4 × nível da vítima. Nada é tirado da vítima.
- Anti-farm: a mesma vítima não dá ouro de novo por 10 min.

## Mercado
- Anunciar: taxa de 2% do preço (mín. 1 ouro), não devolvida. O item sai do inventário e fica guardado.
- Comprar: precisa de ouro e espaço; o vendedor recebe na hora (ou ao entrar, se estava fora).
- Sem duplicação: uma thread decide tudo; anúncio vendido some antes de qualquer outra compra.
- Limites: 20 anúncios por jogador, preço de 1 a 1 bilhão; itens vinculados à conta não entram.
- Persistência: dados/mercado.json (anúncios + ouro a receber).

## Evento de lançamento — Orc Gigante (seções 24 e 25)
- Aparece nos Campos de Valtena, 3x maior, força do 1º Boss de masmorra (nível 6), vida para muita gente.
- Normal → 1ª Fúria → 2ª Fúria (a cada fase: vida cheia, +35% vida, +15% ataque).
- Recompensa igual para todo mundo que causou dano: ouro e XP de Boss nível 300 (acima dos Bosses comuns de Elficardia), 2 joias da própria raça, 30% de chance de item Raro.
- Respawn: 1 h (configurável de 10 min a 1 h: --evento-respawn-min).
- Fica na arena (não persegue até a vila).
- Limite conhecido: quem desconectar antes da queda não recebe (recompensa entregue só a quem está online).

## Ainda não (próximas etapas)
- Masmorras e missões no modo online (instâncias por grupo, saque dividido/disputado aplicado).
