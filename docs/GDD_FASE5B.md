# GDD curto — Fase 5B: masmorras e missões online

## Masmorras online (instância por grupo)
- **Entrar:** perto da entrada (até 7 m), masmorra já descoberta, vivo e fora de outra masmorra. O servidor confere tudo.
- **Instância:** uma por grupo e por masmorra; quem está sozinho ganha a sua. Membros do mesmo grupo caem na mesma instância (até 8).
  Fica longe do mundo (x ≥ 2000, 120 m entre instâncias), então ninguém de fora vê ou atinge nada lá dentro.
- **Layout:** igual ao offline — início 16 m, áreas de 34 m, sala do Boss 40 m. Só a área atual fica acordada; a porta
  segura todos (servidor limita a posição). Área limpa → próxima abre. Todas limpas → sala do Boss abre.
- **Inimigos não reaparecem sozinhos.** Boss derrotado volta em 3 min; aí todos voltam ao início e os inimigos renascem.
- **Morreu lá dentro:** renasce no início da mesma instância.
- **Sair:** círculo de saída no início → volta para a frente da entrada. Instância vazia é encerrada (quem voltar começa do zero).
  Desconectar dentro: o save guarda a posição da entrada.
- **Saque (escolhido pelo líder no grupo):**
  - *Dividir:* golpe final leva o drop normal; os outros membros dentro da instância ganham o mesmo XP (sem ouro e sem itens).
    No Boss, **cada membro** recebe a própria recompensa de Boss.
  - *Disputar:* só quem dá o golpe final ganha, inclusive no Boss.
- **PvP do grupo:** se o líder ligar, membros podem se atacar dentro da masmorra (proteção de 15 min continua valendo).
- **Boss:** mesmo visual por masmorra da prévia; atributos de `BossScaling`. IA: a mesma do corpo a corpo comum
  (o cérebro especial do Boss com fúria ainda é só do modo offline/evento).

## Missões online
- Aceitar só falando com a NPC de missões **dentro da vila do reino da missão** (o servidor confere a região).
- Os inimigos nascem espalhados pela região da missão, 3 a 5 por ciclo, e **só existem para você** (outros não veem nem atacam).
  Marcador amarelo em cima. Nunca são demoníacos.
- Contagem, conclusão e recompensa automática ficam no servidor (Core `MissionTracker`). Abandonar remove os inimigos.
- Dentro de masmorra não nascem inimigos de missão.

## Limites conhecidos
- 200 instâncias simultâneas no máximo (cada uma com até 8 jogadores).
- Missão ativa não é salva ao sair (como no offline): reconectou, aceite de novo. O que já foi concluído fica salvo.
