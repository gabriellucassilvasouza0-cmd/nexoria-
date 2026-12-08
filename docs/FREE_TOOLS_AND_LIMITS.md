# Ferramentas gratuitas e limites reais

Pesquisado em 04/12/2026. Preços e cotas mudam — **reconfirme antes de depender de qualquer número**.

| Item | O que usar | Limite / condição encontrada | Observação |
|---|---|---|---|
| Engine | **Unity 6.3 LTS** | Suporte de 2 anos, até dez/2027. Unity Personal é grátis para receita **e** captação abaixo de US$ 200 mil nos últimos 12 meses; a tela "Made with Unity" é opcional no Unity 6. | O site da Unity também cita um "Unity 6.7 LTS"; não confirmei que já esteja disponível. Fique no 6.3 LTS salvo teste seu. **Monetização futura:** se passar de US$ 200 mil, a licença Pro (US$ 2.310/ano por assento) passa a ser obrigatória. |
| Netcode | Netcode for GameObjects (grátis) / Mirror / Fish-Net (open source) | Nenhum dos três inclui hospedagem. Custo está na infraestrutura. | Escolha final na Fase 5 após teste de carga. |
| Backend de regras | `Nexoria.Server` (.NET) + PostgreSQL | Grátis em licença; paga a hospedagem. | Compartilha `Nexoria.Core`. |
| Backend alternativo | Nakama (Apache-2.0, auto-hospedado) | Servidor roda Go/Lua/TypeScript, **não C#**. Cliente Unity oficial grátis. | Plano B. |
| Hospedagem | Oracle Cloud Always Free (Ampere A1) | **Conflito de fontes:** a documentação em cache ainda diz 4 OCPU/24 GB, mas notícias de jul/2026 reportam redução para **2 OCPU/12 GB** (desde 15/06/2026), com instâncias acima do limite desativadas. | Planeje com **2 OCPU/12 GB** e confirme na sua conta. Exige cartão para cadastro; **não ative plano pago**. |
| Autenticação | Login Google / Google Play Games v2 / Facebook | Play Games v2 exige plugin Unity v11.01+ e a troca do *server auth code* no seu servidor. Play Games só funciona no Android. | PC usa Google Sign-In/Facebook. Cada provedor exige cadastro de app (Google Play Console, Meta for Developers). |
| Alternativa de auth | Firebase Authentication (Spark, sem cartão) | Sem cobrança no plano Spark; SMS/telefone não está disponível nele. | Opcional; dá para verificar tokens direto no servidor. |
| Código/CI | GitHub | Repositório privado grátis. | Backups automáticos antes de update: script no servidor (Fase 6). |

## O que NÃO é viável de graça (e o que fazer)
- **MMO global ilimitado com 5 regiões:** não. Começar com 1 região e limite de jogadores (ver ARCHITECTURE §3).
- **Anti-cheat "à prova de hack" no cliente:** não existe. A proteção real é o servidor autoritativo.
- **Banco e servidor sempre ligados sem custo garantido:** as cotas gratuitas podem mudar sem aviso (ex.: o caso Oracle). Mantenha backup exportável e a infraestrutura atrás de interfaces.
- **Assets gratuitos "prontos":** exigem checar a licença um a um. O plano é arte original/procedural e placeholders.
- **Capacidade de jogadores simultâneos:** não há número medido. Será medido na Fase 5; até lá, não prometa nada.
