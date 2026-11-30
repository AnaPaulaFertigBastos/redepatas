# Modelo do banco de dados — RedePatas

Atualizado em 29/11/2026 conforme o mapeamento de entidades em `ApiContext.cs`, o snapshot do Entity Framework Core e as migrations até `20261128155029_AdicionarPushDevices`. O esquema descrito corresponde a um banco com todas essas migrations aplicadas.

O diagrama Mermaid atualizado está em [modelo_logico_redepatas.mmd](modelo_logico_redepatas.mmd). O arquivo visual `modelo_logico_redepatas.drawio` corresponde à versão anterior e precisa ser sincronizado antes de ser usado como referência do esquema atual.

## Alterações em relação ao diagrama anterior

| Item | Esquema atual |
| --- | --- |
| Dispositivos de push | Tabela `push_device` com usuário, token único, plataforma e datas de criação e atualização |
| Manutenção | Tabela `manutencao_ponto` com `acao`, `situacao` e `criada_em` |
| Campos da manutenção anterior | A definição atual contém as FKs `ponto_id` e `usuario_id`. Os campos propostos `recurso_codigo`, `observacao` e `ocorrido_em` foram retirados do diagrama |
| Acompanhamento | Tabela `acompanhamento_ponto`, com chave primária composta por `usuario_id` e `ponto_id` |
| Data de acompanhamento | O esquema atual contém apenas as duas colunas da chave composta |
| Responsável pelo ponto | Campo `responsavel_informado` em `ponto_apoio` |
| Preferências e histórico de notificações | `preferencia_alerta` e `notificacao` pertenciam ao planejamento e foram retiradas do diagrama atual |
| Tipos | Códigos de UF e município são `varchar(2)` e `varchar(7)`. Coordenadas são `numeric(9,6)`, e senhas são armazenadas em `senha_hash` do tipo `text` |
| Animais, geografia e fotos | As migrations já incluem `animal`, `avistamento`, `uf`, `municipio` e os três vínculos possíveis de `foto` |

## Entidades

| Tabela | Finalidade |
| --- | --- |
| `usuario` | Conta, e-mail único, hash de senha, status e data de criação |
| `token_renovacao` | Hash único do token de renovação, usuário, expiração e revogação opcional |
| `push_device` | Dispositivos cadastrados para receber notificações via FCM |
| `uf` | Catálogo de unidades federativas |
| `municipio` | Catálogo de municípios com código IBGE e UF |
| `ponto_apoio` | Localização, descrição, responsável informado, frequência, quantidade estimada e situação do ponto |
| `recurso` | Catálogo de recursos |
| `ponto_recurso` | Recursos oferecidos por ponto, sua situação e última verificação opcional |
| `manutencao_ponto` | Ação e situação registradas por um usuário em um ponto |
| `acompanhamento_ponto` | Associação entre usuários e pontos acompanhados |
| `animal` | Identificação, descrição, situação e autor do cadastro do animal |
| `avistamento` | Evento com autor, coordenadas, observação, data e animal opcional |
| `foto` | URL do arquivo, autor, data e vínculo com ponto, avistamento ou manutenção |

## Como ler o Mermaid

- `PK` identifica chave primária, `FK` identifica chave estrangeira e `UK` identifica unicidade.
- Nas tabelas `ponto_recurso` e `acompanhamento_ponto`, as duas colunas `PK, FK` formam juntas a chave primária.
- Campos marcados como opcionais aceitam `NULL`. Os demais campos são obrigatórios no esquema.
- `||` representa exatamente um, `|o` representa zero ou um e `o{` representa zero ou vários.
- `timestamptz` representa o tipo PostgreSQL `timestamp with time zone`.
- As coordenadas indicadas como `numeric` têm precisão física `numeric(9,6)`.

## Restrições do banco

- `usuario.email`, `token_renovacao.token_hash` e `push_device.token` têm índices únicos.
- `ponto_apoio` e `avistamento` limitam latitude ao intervalo de -90 a 90 e longitude ao intervalo de -180 a 180.
- `ponto_apoio.quantidade_animais_estimada` deve ser maior ou igual a zero.
- `ponto_recurso.situacao` aceita `disponivel`, `precisa_repor` ou `indisponivel`.
- Cada registro de `foto` exige exatamente um vínculo preenchido entre `ponto_id`, `avistamento_id` e `manutencao_id`. Um `CHECK` garante essa regra. As três relações opcionais no diagrama devem ser interpretadas em conjunto com essa exclusividade.
- `municipio_codigo_ibge` é opcional em pontos e avistamentos. A UF é obtida pelo município.
- `animal_id` é opcional em avistamentos.
- `responsavel_informado` é texto informado no cadastro. O autor é identificado pela FK `criado_por_usuario_id`.

## Exclusões e integridade referencial

| Ao excluir | Comportamento configurado |
| --- | --- |
| Usuário | Cascata para tokens de renovação, dispositivos push e acompanhamentos. Referências como autor de ponto, animal, avistamento, manutenção ou foto restringem a exclusão |
| Ponto de apoio | Cascata para recursos associados, manutenções, acompanhamentos e fotos vinculadas ao ponto |
| Animal | Define `animal_id` como nulo nos avistamentos existentes |
| Avistamento | Cascata para fotos vinculadas ao evento |
| Manutenção | Cascata para fotos vinculadas ao registro |
| UF, município ou recurso | As referências existentes restringem a exclusão |

## Localização e índices

As coordenadas são armazenadas diretamente em `ponto_apoio` e `avistamento`. O modelo atual usa campos numéricos e FKs de município opcionais. Colunas espaciais PostGIS, polígonos municipais e índices GiST pertenciam às propostas anteriores.

Além dos índices de chaves estrangeiras e dos índices únicos, o mapeamento inclui índices em `manutencao_ponto.criada_em`, `avistamento.visto_em` e no par `avistamento(municipio_codigo_ibge, visto_em)`.

A existência das tabelas de UF e município descreve o esquema disponível. O preenchimento dos catálogos e a atribuição de município dependem dos dados e fluxos da aplicação.

## Aplicação das migrations

Na pasta `backend/rede-patas-backend`, com a conexão PostgreSQL e a credencial Firebase configuradas, execute o comando abaixo.

```powershell
dotnet run --project rede-patas-backend --launch-profile http -- --migrate
```

Consulte o [guia de configuração na raiz](../../README.md) para configurar banco, credenciais e execução. A tabela interna `__EFMigrationsHistory` registra as migrations aplicadas e foi omitida do diagrama de domínio.
