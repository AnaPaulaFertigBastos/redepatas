# Arquitetura lógica — RedePatas

Esta descrição foi elaborada em 29/11/2026 a partir dos arquivos do projeto lidos nesta conversa. Uma falha no ambiente de execução impediu uma nova leitura dos arquivos e a revisão do diagrama draw.io existente. O diagrama Mermaid correspondente está em [arquitetura_logica_redepatas.mmd](arquitetura_logica_redepatas.mmd).

## Componentes e responsabilidades

| Componente | Responsabilidade e localização |
| --- | --- |
| Aplicativo Flutter | Interface e coordenação do estado em `frontend/lib/`. O ponto de entrada inicializa o serviço de push e abre o aplicativo |
| Autenticação do aplicativo | `frontend/lib/auth/` contém o controlador de autenticação, cliente HTTP, implementação de demonstração e armazenamento da sessão com `flutter_secure_storage` |
| Acesso aos dados | `frontend/lib/data/` contém os repositórios. `API_BASE_URL`, definida na compilação, seleciona a integração HTTP ou o modo de demonstração |
| API ASP.NET Core | `backend/rede-patas-backend/rede-patas-backend/`. Controllers recebem as chamadas, validam os dados e usam o contexto de banco e os serviços registrados |
| Entity Framework Core | `Data/ApiContext.cs` mapeia as entidades. O provedor Npgsql conecta a API ao PostgreSQL. As migrations versionam o esquema |
| PostgreSQL | Persiste usuários, tokens de renovação, dispositivos push, pontos, recursos, manutenções, acompanhamentos, animais, avistamentos, UFs, municípios e metadados das fotos |
| Arquivos de fotos | A API disponibiliza arquivos locais sob `wwwroot`, incluindo uploads de pontos. A tabela `foto` guarda a URL do arquivo e seus vínculos |
| Firebase Admin SDK | `Services/PushNotificationService.cs` envia mensagens FCM. A API obtém a credencial por Application Default Credentials e configura o ID do projeto em `Program.cs` |
| Firebase Cloud Messaging | Entrega notificações aos aparelhos cadastrados. O Flutter recebe mensagens e trata a abertura a partir do aviso |
| Mapa e recursos do aparelho | `flutter_map` usa tiles do OpenStreetMap. `geolocator` obtém a localização e `image_picker` permite selecionar imagens |

## Fluxo de autenticação

O Flutter envia cadastro ou login à API por HTTP com JSON. A API usa hash de senha do ASP.NET Core Identity e emite tokens Bearer do ASP.NET Core. O token de renovação é armazenado no banco como hash. O aplicativo salva a sessão com `flutter_secure_storage`, restaura a sessão ao iniciar e envia o token de acesso nas chamadas autenticadas.

As rotas de autenticação estão em `/api/auth/register`, `/api/auth/login`, `/api/auth/me`, `/api/auth/refresh` e `/api/auth/logout`. A renovação rotaciona o token e o logout revoga o token de renovação. O login e a persistência das contas são responsabilidades da API e do PostgreSQL.

## Fluxo dos dados e fotos

Os repositórios HTTP traduzem as ações do aplicativo em chamadas à API. Os controllers executam as operações com `ApiContext`, que persiste os dados pelo EF Core/Npgsql. O cadastro de pontos aceita uma foto opcional em base64. O backend grava o arquivo e disponibiliza sua URL como conteúdo estático. A tabela `foto` registra os metadados e permite vínculo exclusivo com ponto, avistamento ou manutenção.

O esquema atual tem 13 tabelas de domínio. As coordenadas são armazenadas como `numeric(9,6)` e os municípios são referenciados opcionalmente por código IBGE. Consulte [MODELO_LOGICO_BANCO.md](MODELO_LOGICO_BANCO.md) para os campos, vínculos e restrições.

## Fluxo de notificações

1. O aplicativo inicializa o Firebase a partir da configuração nativa Android ou iOS.
2. Após autorização do usuário, o serviço de push obtém o token FCM do aparelho.
3. A chamada autenticada `PUT /api/me/push-devices` associa o token ao usuário na tabela `push_device`. A remoção usa `DELETE` na mesma rota.
4. `PushNotificationService` consulta os dispositivos do usuário e envia a mensagem pelo Firebase Admin SDK ao FCM.
5. O FCM entrega a mensagem ao aparelho. O aplicativo trata recebimento e abertura do aviso.

O endpoint autenticado `POST /api/me/push-devices/test` permite testar o envio. A estrutura conferida contém cadastro de aparelhos e serviço de envio. A regra de alertas automáticos após quatro horas aparece como proposta na documentação anterior e precisa de verificação da implementação antes de ser descrita como um fluxo operacional.

## Configuração e execução

`ConnectionStrings__Postgres` fornece a conexão com o banco e `GOOGLE_APPLICATION_CREDENTIALS` aponta para a chave de conta de serviço usada no servidor. O código conferido configura o projeto Firebase `redepatas-d0097`. Ao usar outro projeto, ajuste o ID no backend e as configurações nativas do aplicativo para o mesmo projeto.

No Flutter, `API_BASE_URL` é informada com `--dart-define`. Sem esse valor, a aplicação seleciona os serviços de demonstração. A disponibilidade de tabelas no banco e a seleção dos repositórios devem ser consideradas ao verificar quais fluxos da interface persistem dados.

A API aplica as migrations quando executada com `--migrate`. A inicialização do Firebase acontece antes do processamento dessa opção e exige a credencial configurada. O perfil HTTP usa a porta 5231 e o HTTPS usa a porta 7052. Consulte o [README da raiz](../../README.md) para os comandos e a conexão do emulador com a API.

O diagrama representa os componentes lógicos. Hospedagem, serviços gerenciados e infraestrutura de produção dependem da implantação escolhida.
