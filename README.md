# RedePatas

Aplicativo **exclusivo para Android**, desenvolvido em Flutter, para cadastrar e acompanhar animais e pontos de apoio. A API usa ASP.NET Core e PostgreSQL; as notificações usam Firebase Cloud Messaging (FCM).

Este guia explica a instalação em Windows com PowerShell, desde a criação do projeto Firebase até a execução no emulador ou celular Android. As pastas de outras plataformas geradas pelo Flutter não representam plataformas suportadas pelo projeto.

## 1. Instalar as ferramentas

| Ferramenta | O que preparar |
| --- | --- |
| Git | Comando `git` disponível no terminal |
| .NET SDK 10 | Necessário para compilar a API, cujo alvo é `net10.0` |
| PostgreSQL e pgAdmin | Servidor local iniciado; anote usuário, senha e porta. O exemplo usa `5432` |
| Flutter SDK | Versão com Dart compatível com `^3.13.3`, conforme `frontend/pubspec.yaml` |
| Android Studio | Android SDK, SDK Platform-Tools (ADB), Android Emulator e um dispositivo virtual com Google Play Services |
| JDK | Versão compatível com Gradle 9.3.1 e Android Gradle Plugin 9.1.0; o código Android tem alvo Java 17. Confira o Java selecionado em `flutter doctor -v` |
| Conta Google | Acesso ao console Firebase e permissão para obter a configuração e gerar a chave de serviço |

Confira as instalações em um novo terminal:

```powershell
git --version
dotnet --list-sdks
flutter --version
flutter doctor -v
flutter doctor --android-licenses
```

Resolva as pendências de Android indicadas pelo `flutter doctor`. No Android Studio, abra **Tools > SDK Manager** para instalar componentes do SDK e **Tools > Device Manager** para criar o emulador.

## 2. Baixar o projeto

```powershell
git clone https://github.com/AnaPaulaFertigBastos/redepatas.git
cd redepatas
```

Os próximos passos partem dessa pasta, chamada **raiz do repositório**.

| Caminho | Conteúdo |
| --- | --- |
| `.env` | Configuração local compartilhada pelo backend e pelo build Android |
| `.env.example` | Modelo das variáveis que devem ser preenchidas |
| `backend/rede-patas-backend/` | Solução da API |
| `backend/rede-patas-backend/rede-patas-backend/` | Projeto executável da API e migrations |
| `frontend/` | Projeto Flutter; execute os comandos do app nesta pasta |
| `frontend/run.ps1` | Inicia o app usando a URL da API do `.env` |
| `frontend/android/` | Configuração nativa Android |
| `frontend/docs/` | Documentação complementar |

## 3. Criar ou acessar o projeto no Firebase

### 3.1. Projeto da equipe ou projeto próprio

A configuração atual da equipe usa o ID **`redepatas-e909d`**. Para usar esse mesmo projeto, peça acesso ao responsável e selecione-o no [console Firebase](https://console.firebase.google.com/). Você não precisa criar outro projeto.

Para criar seu próprio ambiente:

1. Acesse o [console Firebase](https://console.firebase.google.com/) com sua conta Google.
2. Clique em **Criar um projeto** ou **Adicionar projeto**.
3. Preencha o nome como **RedePatas**.
4. Confira o **ID do projeto** sugerido e anote-o.
5. Conclua o assistente. Google Analytics é opcional para este fluxo.

O nome **RedePatas** é um nome de exibição. O ID é único: um projeto novo terá seu próprio ID, que deve ser usado em `FIREBASE_PROJECT_ID`. Não tente reutilizar o ID da equipe em outro projeto. Mais detalhes na [documentação sobre identificadores Firebase](https://firebase.google.com/docs/projects/learn-more).

### 3.2. Cadastrar o aplicativo Android

Dentro do projeto Firebase:

1. Na **Visão geral do projeto**, clique no ícone **Android** ou em **Adicionar app > Android**. Cadastre um app Android mesmo que o código seja Flutter.
2. Preencha os campos:

| Campo | Valor |
| --- | --- |
| Nome do pacote Android | `br.com.redepatas.redepatas` — deve ser exatamente esse |
| Apelido do app | `RedePatas Android` |
| SHA-1, se exibido | Pode deixar vazio para o fluxo atual de notificações |

3. Clique em **Registrar app**.
4. Baixe o arquivo **`google-services.json`** e guarde-o para consultar os valores na próxima seção.
5. Conclua o assistente. As dependências Firebase já estão configuradas no repositório.

Para baixar novamente: **engrenagem ao lado de Visão geral do projeto > Configurações do projeto > Geral > Seus aplicativos > aplicativo Android > google-services.json**.

Neste projeto, o Gradle gera os recursos Android diretamente do `.env`. Por isso, o JSON baixado serve como fonte dos valores; **não é necessário colocá-lo em `frontend/android/app/` nem adicionar o plugin Google Services novamente**.

Referência: [cadastro de aplicativo Android no Firebase](https://firebase.google.com/docs/android/setup).

### 3.3. Gerar a chave de conta de serviço para a API

No **mesmo projeto Firebase** usado pelo Android:

1. Abra **engrenagem > Configurações do projeto > Contas de serviço**.
2. Na área **Firebase Admin SDK**, clique em **Gerar nova chave privada** e confirme.
3. Crie uma pasta `Firebase` na sua pasta de usuário do Windows.
4. Salve o JSON baixado nessa pasta com o nome **`redepatas-admin.json`**.

Exemplo de caminho:

```text
C:/Users/SEU_USUARIO/Firebase/redepatas-admin.json
```

| Arquivo | Finalidade |
| --- | --- |
| `google-services.json` | Configuração do cliente Android; consulte seus valores para preencher o `.env` |
| `redepatas-admin.json` | Credencial privada de conta de serviço; a API lê esse arquivo para enviar notificações |

São arquivos diferentes. Não use o `google-services.json` como credencial da API. O JSON administrativo deve conter campos como `type: service_account`, `project_id`, `client_email` e `private_key`. Mantenha esse arquivo fora do repositório e do aplicativo.

Referência: [configuração do Firebase Admin SDK](https://firebase.google.com/docs/admin/setup).

## 4. Criar e preencher o .env

Na raiz do repositório, copie o modelo **somente se ainda não existir um `.env`**:

```powershell
Copy-Item .env.example .env
notepad .env
```

O arquivo deve ficar ao lado deste README, e não dentro de `frontend` ou `backend`.

### 4.1. Valores do Firebase

Abra o `google-services.json` baixado. Dentro de `client`, use o cliente cujo `android_client_info.package_name` é `br.com.redepatas.redepatas`.

| Variável no `.env` | Valor que deve copiar do JSON |
| --- | --- |
| `FIREBASE_PROJECT_ID` | `project_info.project_id` |
| `FIREBASE_ANDROID_APP_ID` | `client[].client_info.mobilesdk_app_id` do cliente Android |
| `FIREBASE_API_KEY` | `client[].api_key[0].current_key` do mesmo cliente |
| `FIREBASE_MESSAGING_SENDER_ID` | `project_info.project_number` |
| `FIREBASE_STORAGE_BUCKET` | `project_info.storage_bucket`; se ausente, deixe vazio, pois o app atual não usa Firebase Storage |

Copie os valores completos. O App ID Firebase é uma sequência como `1:...:android:...`; ele é diferente do pacote Android. Não deduza o bucket pelo nome do projeto: use o valor fornecido no JSON.

### 4.2. Exemplo completo

O exemplo abaixo usa o ID atual da equipe. Substitua os campos indicados pelos valores do seu projeto e da sua máquina:

```dotenv
FIREBASE_PROJECT_ID=redepatas-e909d
FIREBASE_ANDROID_APP_ID=COLE_O_MOBILESDK_APP_ID
FIREBASE_API_KEY=COLE_O_CURRENT_KEY
FIREBASE_MESSAGING_SENDER_ID=COLE_O_PROJECT_NUMBER
FIREBASE_STORAGE_BUCKET=COLE_O_STORAGE_BUCKET

FIREBASE_CREDENTIALS_PATH=C:/Users/SEU_USUARIO/Firebase/redepatas-admin.json
ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=redepatas;Username=postgres;Password=SUA_SENHA"

API_BASE_URL=http://10.0.2.2:5231
```

| Variável | Como preencher |
| --- | --- |
| `FIREBASE_CREDENTIALS_PATH` | Caminho completo para o JSON de conta de serviço. Prefira barras `/`. Não cole o conteúdo da chave privada nessa variável |
| `ConnectionStrings__Postgres` | Host, porta, banco, usuário e senha do seu PostgreSQL. Preserve os dois sublinhados em `ConnectionStrings__Postgres` |
| `API_BASE_URL` | Endereço do backend visto pelo Android; escolha na tabela da seção 7 |

Se `FIREBASE_CREDENTIALS_PATH` ficar vazio, a API procura automaticamente `%USERPROFILE%\Firebase\redepatas-admin.json`. Se não encontrar, tenta Application Default Credentials, incluindo `GOOGLE_APPLICATION_CREDENTIALS`.

A API e as ferramentas de migrations carregam o `.env` automaticamente. O build Android lê os valores públicos do Firebase; `run.ps1` passa somente `API_BASE_URL` ao Flutter. Variáveis já definidas no ambiente têm prioridade sobre o arquivo. O `.env` é ignorado pelo Git.

Depois de alterar o `.env`, pare e reinicie a API e o app. Mudanças no Firebase exigem uma nova compilação Android; hot reload não basta. Ao trocar de projeto, atualize todos os valores Firebase e a chave de serviço juntos.

## 5. Criar o banco PostgreSQL

Inicie o servidor PostgreSQL. No pgAdmin, conecte ao servidor e selecione **Databases > Create > Database**. Informe o nome **`redepatas`** e salve.

Alternativamente, conectado ao banco administrativo `postgres`, execute:

```sql
CREATE DATABASE redepatas;
```

Confira se o usuário e a senha em `ConnectionStrings__Postgres` correspondem à instalação local. O usuário precisa de permissão para criar e alterar tabelas. As tabelas serão criadas pelas migrations existentes, na próxima etapa.

## 6. Executar o backend

Abra um terminal na raiz do repositório. Com o `.env`, o JSON administrativo e o banco preparados:

```powershell
cd backend/rede-patas-backend
dotnet restore
dotnet build
dotnet run --project rede-patas-backend --launch-profile http -- --migrate
```

O comando com `--migrate` aplica as migrations pendentes e encerra. Configure também a credencial Firebase antes dele: a inicialização atual da API carrega o Firebase mesmo ao aplicar migrations.

Depois, inicie o servidor:

```powershell
dotnet run --project rede-patas-backend --launch-profile http
```

**Mantenha esse terminal aberto enquanto usa o app.** O perfil `http` atual escuta em `http://0.0.0.0:5231`. No próprio computador, confira a API pelo navegador:

```text
http://localhost:5231/openapi/v1.json
```

Esse endereço exibe o documento JSON OpenAPI em desenvolvimento. Confira também a mensagem `Now listening on` no terminal.

O guia usa HTTP local na porta `5231`. O perfil chamado `https` também está configurado como HTTP no `launchSettings.json` atual; seu nome não indica que a API atende na antiga porta `7052`.

## 7. Executar o aplicativo Android

Abra **outro terminal**, na raiz do repositório. O terminal do backend deve continuar aberto.

### 7.1. Escolher como o Android acessará a API

Defina `API_BASE_URL` no `.env` conforme o dispositivo:

| Dispositivo | `API_BASE_URL` | Preparação |
| --- | --- | --- |
| Emulador padrão do Android Studio | `http://10.0.2.2:5231` | Acessa o computador hospedeiro; não precisa de `adb reverse` |
| Celular Android conectado por USB | `http://127.0.0.1:5231` | Habilite depuração USB e execute `adb reverse`, conforme abaixo |
| Celular Android pela mesma rede Wi-Fi | `http://IP_DO_COMPUTADOR:5231` | Mesma rede; consulte o IP com `ipconfig` e permita a porta `5231` no firewall da rede privada |

No Android, `localhost` aponta para o próprio dispositivo. No emulador padrão, use `10.0.2.2` para alcançar a API do computador. O manifesto de debug já permite HTTP local com `usesCleartextTraffic="true"`.

### 7.2. Rodar no emulador

1. Abra **Android Studio > Tools > Device Manager**.
2. Crie ou inicie um emulador com Google Play Services, preferencialmente uma imagem **Google Play**.
3. Aguarde a tela inicial do Android aparecer e ficar utilizável.
4. No segundo terminal:

```powershell
cd frontend
flutter pub get
flutter devices
.\run.ps1
```

Se houver mais de um dispositivo, informe o ID listado por `flutter devices`:

```powershell
.\run.ps1 -d emulator-5554
```

Substitua `emulator-5554` pelo ID real. O script lê `API_BASE_URL` do `.env`, compila, instala e abre o app. A primeira compilação pode demorar vários minutos. Para encerrar o Flutter, pressione `q` no terminal.

### 7.3. Rodar em celular Android por USB

No celular, habilite **Opções do desenvolvedor > Depuração USB**, conecte-o ao computador e aceite a autorização de depuração na tela. No `.env`, use `API_BASE_URL=http://127.0.0.1:5231`.

Dentro de `frontend`, execute:

```powershell
adb devices
adb -s ID_ANDROID reverse tcp:5231 tcp:5231
.\run.ps1 -d ID_ANDROID
```

Substitua `ID_ANDROID` pelo identificador real. Refaça o `adb reverse` se desconectar ou reiniciar o dispositivo.

Se `adb` não for reconhecido, adicione `%LOCALAPPDATA%\Android\Sdk\platform-tools` ao `PATH` ou invoque-o pelo caminho completo:

```powershell
& "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe" devices
```

### 7.4. Entrar no aplicativo

Com a API em execução e `API_BASE_URL` preenchida, use **Registre-se** para criar uma conta no banco local. A senha deve ter entre 8 e 128 caracteres. Depois, teste o login e o cadastro de dados.

Para usar o modo de demonstração, deixe `API_BASE_URL=` vazio e execute novamente `run.ps1`. Esse modo permite a conta de demonstração `voluntario@redepatas.app` / `123456` e não valida a integração com seu PostgreSQL.

Se executar `flutter run` manualmente, informe a URL, pois esse comando sozinho não lê o `.env`:

```powershell
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5231
```

## 8. Testar as notificações

1. Confira se a configuração Android e a conta de serviço pertencem ao mesmo projeto Firebase.
2. Aplique as migrations da API, incluindo a tabela de dispositivos push.
3. Entre no app com uma conta da API.
4. Abra **Alertas > Ativar notificações no celular** e conceda a permissão.
5. Para testar o envio da API, faça `POST /api/me/push-devices/test`, autenticado com `Authorization: Bearer TOKEN_DA_SESSAO`, usando um cliente HTTP.

O Firebase é usado para notificações. O cadastro e o login são realizados pela API; os dados ficam no PostgreSQL.

## 9. Próximas execuções e atualizações

Depois da configuração inicial, basta manter o PostgreSQL e o dispositivo Android iniciados, abrir dois terminais na raiz e executar:

**Terminal 1 — backend:**

```powershell
cd backend/rede-patas-backend
dotnet run --project rede-patas-backend --launch-profile http
```

**Terminal 2 — app:**

```powershell
cd frontend
.\run.ps1
```

Após receber alterações com `git pull`, execute novamente `dotnet restore`, aplique `--migrate` antes de iniciar a API e rode `flutter pub get` no frontend. Se usar USB, confira o encaminhamento `adb reverse`.

## 10. Problemas frequentes

| Problema | Como resolver |
| --- | --- |
| Variável Firebase ausente no build | Crie o `.env` na raiz e preencha os campos do `.env.example` |
| `Your default credentials were not found` | Confira `FIREBASE_CREDENTIALS_PATH` ou salve a chave no caminho padrão |
| `Error deserializing JSON credential data` | Use o JSON de conta de serviço completo; o `google-services.json` não serve como chave da API |
| Conexão PostgreSQL recusada ou senha inválida | Inicie o PostgreSQL e confira host, porta, banco, usuário e senha do `.env` |
| Tabela inexistente | Execute o comando da API com `--migrate` |
| `Connection refused` ao registrar ou entrar | Confira se a API está aberta na porta `5231` e se `API_BASE_URL` corresponde ao dispositivo |
| App continua usando uma URL anterior | Encerre e execute `run.ps1` novamente; confira se existe `API_BASE_URL` definida no ambiente do terminal |
| PowerShell bloqueia `run.ps1` | Para liberar apenas a sessão atual, execute `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` e tente novamente |
| APK compilou, mas a instalação falhou com `Cannot access system provider: settings` ou erro de `StorageManager` | Pare o emulador e use **Device Manager > menu do dispositivo > Cold Boot**. Aguarde a tela inicial antes de executar o app |
| Emulador continua falhando após Cold Boot | Use **Wipe Data** no menu do dispositivo. Isso apaga os aplicativos e dados desse emulador |
| Avisos de Kotlin, Java 8 ou APIs obsoletas | Avisos não significam falha de build; confira se foi gerado o APK e procure o erro final do comando |
| Notificações não chegam | Confira projeto Firebase, chave de serviço, permissão Android, internet, Google Play Services e cadastro do dispositivo na API |
| HTTP 429 | Aguarde a janela de limite de requisições; o backend permite configurar `RateLimiting__PermitLimit` |

## Referências

- [Console Firebase](https://console.firebase.google.com/)
- [Identificadores do projeto Firebase](https://firebase.google.com/docs/projects/learn-more)
- [Cadastro de aplicativo Android](https://firebase.google.com/docs/android/setup)
- [Firebase Admin SDK](https://firebase.google.com/docs/admin/setup)
- [Recursos de configuração Firebase no Android](https://firebase.google.com/docs/android/google-services-plugin-and-file)
- [Rede do emulador Android](https://developer.android.com/studio/run/emulator-networking)
- [Inicialização Cold Boot](https://developer.android.com/studio/run/emulator-snapshots)
- [Instalação do Flutter](https://docs.flutter.dev/install)
- [Download do .NET SDK](https://dotnet.microsoft.com/download)
- [Download do PostgreSQL](https://www.postgresql.org/download/)
- [Arquitetura do projeto](frontend/docs/ARQUITETURA_LOGICA.md)
