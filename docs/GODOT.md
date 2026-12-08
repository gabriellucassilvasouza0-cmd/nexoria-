# Nexoria no Godot 4 (.NET / C#)

Pasta `Godot/`: o mesmo jogo da versão Unity, portado para Godot 4.7 .NET. **O Core (regras, combate, itens,
evolução, missões, estilos, criação, idiomas) não foi copiado:** o `.csproj` liga `Assets/_Nexoria/Scripts/Core`
diretamente. Unity, Godot e servidor usam o mesmo código e os mesmos 32 arquivos de idioma.

## Abrir
1. Instale o **Godot 4.7 .NET** (versão com C#) e o **.NET SDK 8**. Os dois são gratuitos.
2. Mantenha `Godot/` **dentro** da pasta `Nexoria` (o projeto lê `../Assets` e `../tools`).
3. No Godot: Importar → `Nexoria/Godot/project.godot` → Build (martelo) → F5.
4. Se a sua versão do Godot for outra 4.x, troque `Godot.NET.Sdk/4.7.2` no `Nexoria.csproj` pela sua versão.

## O que está portado
Mundo contínuo (Reino Humano + Elficardia), jogador com movimento/corrida/esquiva/bloqueio/parry, ataques e
estilos de luta, poderes (supremo da raça G, supremo da arma T, forma H, voo Y), inimigos com demoníacos,
Bosses de campo, área de missões, 6 masmorras com portal, HUD, menus (Personagem + opções, Inventário,
Evolução, Missões, Estilos, Criar, Mapa), controles de toque no celular, save local, qualidade gráfica
Baixo/Médio/Alto, 32 idiomas (árabe, persa e urdu da direita para a esquerda, com formas certas das letras,
o que a Unity não fazia), atalhos de teste F5–F10 só em build de depuração.

## Exportar
Projeto → Exportar → adicionar predefinição (Windows, Linux ou Android). Para Android: Android SDK + JDK 17
configurados em Editor → Configurações do editor → Exportar → Android. As predefinições ficam em
`export_presets.cfg`, criado pelo editor (não incluído aqui).

## Limites (honestos)
- **Nunca foi aberto no Godot.** Este ambiente não consegue baixar o Godot nem o pacote Godot.NET.Sdk.
  A checagem feita foi: compilar Core + todo o código Godot contra stubs da API (`tests/GodotStubs.cs`,
  assinaturas conferidas na documentação oficial) e conferir que toda chave de texto fixa existe.
  Rode `Godot/tests/check-godot.sh`. Erros de comportamento (física, layout, câmera) só aparecem jogando.
- **Online ainda não portado:** o cliente de rede (WebSocket para o servidor) existe só na Unity.
  No Godot o jogo roda offline com save local. Porte previsto com `WebSocketPeer`.
- Visual de formas primitivas, como na Unity (sem modelos 3D finais).

## Visual "anime" (Godot)
- Shaders próprios (`src/Visual/ShaderLib.cs`): toon de 3 faixas, sombra fria, luz de contorno (rim), brilho do material, vento na vegetação, contorno por casca invertida, camada de cor para golpe/atordoamento/demoníaco.
- Modelos articulados em código (`src/Visual/*`): 8 raças, monstros, chefes, armas e armaduras, com animação de caminhada, guarda e combos por estilo de luta. Alternar corpo masculino/feminino: aba Personagem.
- Céu quente, névoa com perspectiva aérea, tonemap filmic, saturação/contraste e brilho (só no PC) em `Atmosphere.cs`.
- NPCs de missões e de estilos nas duas vilas (tecla F abre a aba). Loja de teste NÃO portada.
- **Não testado**: nenhum binário do Godot foi usado. Compila só contra stubs; shaders, malhas geradas e desempenho no celular precisam ser conferidos no editor.
