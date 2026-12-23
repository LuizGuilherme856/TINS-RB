# Traduções do TINS-RB

## Editar um texto

1. No Unity, abra **Window > Asset Management > Localization Tables** e selecione a coleção **Campaign** em **String Tables**.
2. Procure a chave ou um trecho da frase. Edite as dez colunas. O comentário da chave explica onde a frase aparece e quais valores ela recebe.
3. Preserve os marcadores de controle, as tags do TextMesh Pro e os índices dos argumentos. A posição dos argumentos pode mudar de acordo com o idioma.
4. Salve e rode **Tools > TINS > Validate Campaign Content**. Na tela inicial, alterne o idioma em **Settings > Language** ou **Configurações > Idioma** e confira a tela de destino.

| Onde aparece | Chave de exemplo |
| --- | --- |
| Botão de jogar | `main.menu.play` |
| Aviso ao reiniciar após uma derrota | `defeat.upgrade.message` |
| Tutorial de recarga | `journey.flash-recharge-timing` |
| Nome e descrição de uma habilidade | `skill.flash-duration.name` e `skill.flash-duration.description` |
| Coleta, transporte e entrega de almas | `hud.souls` |
| Depósitos | `timing.cache.multiple` |
| Descrição da missão de gelo | `planet.nivora.description` |

## Adicionar um texto

Use chaves estáveis, com o contexto da interface e a função do texto. Mantenha o mesmo identificador ao revisar uma frase. Evite montar frases por concatenação, pois a ordem das palavras muda entre idiomas.

- Para um rótulo, use `CampaignText.Get("main.menu.play")`.
- Para valores dinâmicos, use `CampaignText.Format("hud.heal", progresso, meta)`. Em todos os idiomas, mantenha `{0}` e `{1}` e descreva os argumentos no comentário da chave.
- Marque **Smart** para plurais como `{0:plural:coletada|coletadas}`. Teste com zero, um e vários itens.
- Nos tutoriais, mantenha **Smart** desmarcado. O jogo troca `{DASH_BUTTON}`, `{MELEE_BUTTON}`, `{INTERACTION_BUTTON}` e os demais marcadores conforme o dispositivo.
- Para nomes e descrições, use o ID interno da habilidade ou do planeta na chave. Alterar esse ID pode afetar os saves. Os dados antigos dos assets continuam disponíveis para compatibilidade.

## Idiomas e fontes

A preferência `language` usa a ordem abaixo. Preserve os índices dos saves ao adicionar idiomas. A seleção inicial e os dois menus usam a mesma lista em `CampaignText`.

| ID | Código | Idioma |
| --- | --- | --- |
| 0 | en | Inglês |
| 1 | zh-Hans | Chinês simplificado |
| 2 | pt-BR | Português do Brasil |
| 3 | es-ES | Espanhol da Espanha |
| 4 | ru | Russo |
| 5 | de | Alemão |
| 6 | fr | Francês |
| 7 | ja | Japonês |
| 8 | pl | Polonês |
| 9 | ko | Coreano |

A tabela de assets **CampaignFonts** seleciona a fonte **UI**. Português e inglês conservam as fontes originais do tema. Os arquivos TinsUI são subconjuntos de [Noto Sans](https://github.com/google/fonts/tree/main/ofl/notosans), [SC](https://github.com/google/fonts/tree/main/ofl/notosanssc), [JP](https://github.com/google/fonts/tree/main/ofl/notosansjp) e [KR](https://github.com/google/fonts/tree/main/ofl/notosanskr), peso 500, com licenças OFL em `Assets/Localization/Fonts`. O atlas dinâmico só pode desenhar caracteres presentes no TTF. Ao introduzir novos caracteres, confira a cobertura da fonte, incluindo maiúsculas e símbolos. Amplie o subconjunto correspondente se necessário.

## Inicialização e publicação

A seleção inicial usa a preferência já salva em `language`. A troca no jogo usa `LocalizationSettings.SelectedLocale`. As tabelas são locais e usam pré-carregamento assíncrono para atender também ao WebGL.

A coleção e as configurações ficam em `Assets/Localization`. Mantenha os grupos de Addressables e os arquivos `.meta` no controle de versão. Ao publicar, inclua o conteúdo de Addressables atualizado para a plataforma de destino.

Referências da Unity para [tabelas](https://docs.unity3d.com/Packages/com.unity.localization@1.5/manual/StringTables.html), [Smart Strings](https://docs.unity3d.com/Packages/com.unity.localization@1.5/manual/Smart/SmartStrings.html) e [seleção inicial](https://docs.unity3d.com/Packages/com.unity.localization@1.5/manual/LocaleSelector.html).
