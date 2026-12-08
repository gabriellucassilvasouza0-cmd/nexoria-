# Decisões que tomei por padrão (confirme ou mude)

O prompt não define estes pontos. Escolhi um padrão seguro, está no código e nos testes, e é fácil de mudar.

1. **Probabilidades de raça somam 103%.** Humano 50, Elfo 15, Orc 15, Fera 8, Vampiro 3, Anjo 2, Demônio 2, Dragão 8. Como cada jogador recebe uma só raça, o sorteio usa os números como **pesos**. Chance efetiva = peso ÷ 103 (Humano ≈ 48,5%; Elfo/Orc ≈ 14,6%; Fera/Dragão ≈ 7,8%; Vampiro ≈ 2,9%; Anjo/Demônio ≈ 1,9%). Para somar 100 exato, é só ajustar os pesos no catálogo.
2. **Pontos de atributo = 5 × nível, contando o nível 1.** Nível 1 = 5 pontos; nível 500 = 2.500.
3. **Troca de raça:** só a primeira custa 50 rubis (definido). As seguintes custam o mesmo, até você decidir outra regra.
4. **Troca que sorteia a mesma raça:** os 50 rubis são gastos, mas a evolução racial é mantida (zerar só quando a raça muda).
5. **Curva de XP:** não definida no prompt. O código aceita uma função de curva; falta definir (Fase 3).
6. **Humano é raridade Comum.** O prompt só classifica Rara/Épica/Lendária.
7. **Regiões de servidor:** lançar com 1 região (ver ARCHITECTURE §3).
8. **Backend de regras em .NET, não Nakama,** porque o servidor do Nakama não roda C# (ver ARCHITECTURE §3).
9. **Dragão (Épico) e Fera (Rara) têm o mesmo peso (8).** Segue o que você definiu; só observe que uma raça Épica será tão comum quanto uma Rara.
10. **Fúria dispara quando a vida zera** (boss normal: 1 Fúria; de evento: 2). Cura total e aumenta atributos; o de evento também aumenta a vida máxima. O prompt não dá um limiar de vida para a Fúria.
11. **Todos os números de combate são placeholders** (`CombatConfig`, `StatFormulas`, XP por nível, vida/dano dos inimigos e do Boss do protótipo). Balanceamento real vem com testes de jogo.
12. ~~Protótipo distribui os pontos sozinho~~ — **resolvido na Fase 3**: distribuição manual no menu Personagem.
13. **Parry** = bloquear nos primeiros 0,2 s após apertar o botão; atordoa inimigos comuns por 1,5 s. Mecânica minha, o prompt só cita "parry".

## Fase 3

14. **Força das raças por "orçamento" de passivas:** Humano 6%, Raras 12%, Épicas 18%, Lendárias 24% (somando vida, ataque, defesa, magia, velocidade e mana). Garante, e os testes conferem, Elfo = Orc e Anjo = Demônio > Elfo/Orc. Dentro do orçamento, cada raça tem um perfil (Orc força, Elfo magia/velocidade etc.). Números são placeholders.
15. **Evolução racial:** cada etapa amplia as passivas em 15% (etapa 10 = ×2,5) e fortalece os equipamentos em 2% (seção 35: "armas ficam mais fortes conforme evolução racial").
16. **Curva de XP:** 100 × nível^1,5 (nível 1 = 100 XP; 50 ≈ 35 mil; 250 ≈ 395 mil). XP por inimigo ≈ 10 + 10 × nível^1,1; Boss = 15× isso. Placeholder.
17. **Joias raciais:** 5% por inimigo e 25% no baú do Boss. Metade sai da raça de quem deu o golpe final, metade de raça aleatória (as outras podem ser vendidas ao NPC; troca entre jogadores na Fase 5). O prompt só diz "em qualquer região".
18. **Baú do Boss:** 1 rubi, 30% de poção e 1% de arma lendária vêm do prompt. Adicionei: 10% de armadura rara/manto místico (o prompt diz "poderão dropar", sem chance), 25% de joias e 1–3 cristais mágicos.
19. **Poções:** pequena/média/grande/extragrande = +10/15/20/25% por 1/3/6/10 min. Uma poção mais fraca não substitui a ativa e não é gasta.
20. **Equipamentos:** 3 slots (arma, armadura, manto), os tipos citados no prompt. Aprimoramento +8% por nível (+10 = ×1,8). Custo: 40 × fator da raridade × nível² em ouro, mais minério (até +5) ou cristal (+6 a +10).
21. **Shadow Scythe é uma foice**, tipo que não está na lista de armas do prompt. Criei o tipo "Foice" só para ela. Se preferir, ela pode virar espadão.
22. **"Elfo de alto nível racial" com Celestial Bow:** considerei etapa 7 ou mais. Bônus racial com a lendária: +15%.
23. **Missões em levas:** a próxima leva só aparece depois que a atual é derrotada (li assim o exemplo "5 aparecem, objetivo 10"). Uma missão ativa por vez.
24. **Armas à distância:** arco usa stamina e a Precisão define a chance de acerto (70% a 100%); cajado e grimório usam mana e Inteligência. Magia ainda passa pela Defesa do alvo, porque inimigos não têm resistência mágica.
25. **Agilidade:** velocidade (até +50%) e stamina extra para esquivas. Não há chance de esquiva automática.
26. **Kit inicial do protótipo:** espada equipada, armadura de couro, manto, arco, cajado e 2 poções, para testar tudo na hora. O lançamento pode ter outro kit.
27. **O jogo não pausa com o menu aberto**, como será no online.
28. **Atalhos de teste** (F5 nível, F6 joias, F7 rubis, F8 ouro/materiais, F9 lendária) existem só no Editor e em Development Build.

## Fase 4

29. **Mapa provisório:** Reino Humano com 320 × 320 m (Vila de Valtena; Campos de Valtena 1–10; Bosque Cinzento 10–25; Pedreira Velha 25–50; Gruta Escondida, secreta). Elficardia com 320 × 240 m logo ao norte (Fronteira de Lunaris 250–300; Vila de Lunaris; Bosque de Lunaris 300–350). É só o começo de cada reino: as regiões até os níveis 250 e 500 entram aos poucos. Nomes, tamanhos e posições são meus.
30. **Ranks das masmorras:** Valtena tem E, D e C; Lunaris tem C, B e B. O prompt diz que cada vila tem 3 masmorras e que os ranks iniciais são E, D, C e B, mas não diz qual vila fica com qual rank.
31. **Masmorras:** cada uma tem de 2 a 3 áreas, com 10 a 20 inimigos por área. A entrada fica no mundo aberto, perto da vila. Isso não conflita com "sem portais", porque o prompt proíbe portais só entre reinos.
32. **Inimigos demoníacos:** ×1,6 de vida, ×1,4 de ataque e defesa, ×1,3 de stamina e 20% de chance de dar 1 rubi. Boss demoníaco dá de 1 a 5 rubis (1 + nível/100). Inimigos de masmorra também podem nascer demoníacos; os de missão não.
33. **Descobertas no mapa:** uma masmorra é descoberta a 30 m da entrada; uma área secreta, ao pisar nela. Os nomes das regiões e das vilas aparecem no mapa desde o começo.
34. **Boss de campo:** o Guardião de Pedra é nível 8, fica nos Campos de Valtena e volta em 3 minutos. O prompt define 3 minutos só para o Boss de masmorra.
35. **Missões de progressão de Elficardia:** os nomes e os níveis (250, 350 e 425) estão prontos. **A história e os objetivos dependem de você.**
36. **Prévia web:** é uma cópia jogável só para visualização. As regras foram portadas para JavaScript e conferidas contra o Core. Não tem colisão com casas e árvores (na Unity tem). O jogo de verdade continua sendo o da Unity.
## Fase 5 (adicionado em 04/12/2026)
37. **Mudança de decisão (registrada):** em vez de Unity Dedicated Server + Netcode, o servidor autoritativo é C# próprio (Server/) reaproveitando o Core. Motivo: roda hoje sem Unity, testável, gratuito, e o mesmo Core decide as regras no servidor e no cliente. O cliente Unity vai se conectar a ele (Fase 5B, depois de instalar a Unity).
38. **Login Google / Facebook / Play Games:** não implementado. Exige você criar os apps (Google Cloud, Meta for Developers; Play Console custa US$ 25 uma vez). Hoje: conta local (usuário + senha).
39. **Hospedagem na internet:** pendente. Opções gratuitas exigem cartão para verificação (ex.: Oracle Cloud Free). Precisa HTTPS (wss://) — sugestão gratuita: Caddy na frente do servidor.
40. **Capacidade medida:** ver build/loadtest-result.json. Nesta máquina de teste (2 núcleos, robôs no mesmo computador): até ~150 jogadores dentro do orçamento de 50 ms por passo; 200 satura a máquina.
41. **Fase 5B (próxima):** grupos 1–8, masmorras online, PvP (vila segura, proteção de 15 min, regras de ouro do vencedor), mercado (taxa, garantia, itens vinculados bloqueados), eventos (Orc Gigante), missões online, cliente Unity online.
