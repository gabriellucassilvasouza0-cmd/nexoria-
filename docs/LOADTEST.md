# Teste de carga do servidor (Fase 5)

Ambiente: Intel(R) Xeon(R) Processor @ 2.30GHz ×2, Linux 6.18.44-fc-v1252; Mono (Linux), robôs no mesmo computador; 30 s por etapa; 2026-12-04T22:52:04.849Z.
Robôs: andam, correm, esquivam e atacam a 20 entradas/s cada; todos nascem na mesma vila (pior caso de aglomeração).
Orçamento do passo: 50 ms (20 Hz). Fotos do mundo: 10 Hz por jogador, até 40 jogadores mais próximos.

| Jogadores | Passo médio (ms) | Passo p95 (ms) | CPU (1 núcleo) | Fotos/s por jogador | KB/s por jogador | Memória (MB) | Quedas |
|---|---|---|---|---|---|---|---|
| 50 | 2.73 | 6.72 | 12.8% | 10.01 | 9.5 | 14 | 0 |
| 100 | 10.1 | 16.8 | 33.8% | 10.01 | 11.7 | 22 | 0 |
| 150 | 28.04 | 39.93 | 85.7% | 10 | 12.1 | 26 | 0 |
| 200 | 114.46 | 185.61 | 134.6% | 4.37 | 5.6 | 28 | 0 |

Leitura:
- Até ~150 jogadores juntos o servidor fica dentro do orçamento (fotos a 10 Hz, ninguém cai).
- Com 200 a máquina de teste (2 núcleos, dividida com os 200 robôs no mesmo computador) satura: o passo passa de 50 ms
  e as fotos caem para ~4/s. Não dá para separar o custo do servidor do custo dos robôs neste ambiente.
- Próximo passo para subir o teto: medir com os robôs em outro computador e trocar 1 thread por conexão por E/S assíncrona.

Como repetir: `node tools/loadtest/load.mjs 50,100,150,200 30` (gera build/loadtest-result.json).
