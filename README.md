# Ledger-Contacts-API

API REST que guarda contatos como blocos no [Ledger-GRPC](https://github.com/LucasDiasJorge/Ledger-GRPC), um ledger centralizado com evidência de adulteração.

```mermaid
flowchart LR
    C[Cliente HTTP] -->|JSON| A[API REST<br/>este projeto]
    A -->|gRPC<br/>ledger.proto| L[Ledger-GRPC<br/>Rust + RocksDB]
```

## Por que existe

Em um banco comum, alguém pode alterar um contato sem deixar rastro. Aqui cada contato vira um bloco com o hash do bloco anterior: se um bloco gravado for alterado, os hashes deixam de bater e `GET /api/graphs/{graphId}/verify` acusa. O ledger não impede a alteração, ele a torna visível.

É uma prova de conceito.

## Como rodar

### Testes

Precisa só do [.NET 10 SDK](https://dotnet.microsoft.com/download). Nenhum servidor precisa estar no ar.

```bash
dotnet test
```

### Com o Ledger-GRPC

Precisa também de Rust, `protoc` e clang. Na raiz do repositório Ledger-GRPC (a primeira compilação demora, por causa do RocksDB):

```bash
cargo run --bin ledger-grpc
```

Em outro terminal, na raiz deste repositório:

```bash
dotnet run --project src/LedgerContactsApi --launch-profile http
```

O Swagger abre em `http://localhost:5258`. Há exemplos de requisição em `src/LedgerContactsApi/Ledger-Contacts-API.http`.

A conexão é configurada em `src/LedgerContactsApi/appsettings.json`:

| Chave em `GrpcSettings` | Padrão | O que é |
|---|---|---|
| `LedgerServerAddress` | `http://localhost:50051` | Endereço do Ledger-GRPC |
| `DeadlineSeconds` | `5` | Prazo de cada chamada ao ledger |

## Rotas

| Método e rota | O que faz |
|---|---|
| `GET /api/grpc/health` | Diz se o ledger responde |
| `POST /api/graphs` | Cria um grafo (uma cadeia de blocos) |
| `GET /api/graphs` | Lista os grafos; `isValid` e `createdAt` vêm nulos |
| `GET /api/graphs/{graphId}` | Mostra um grafo |
| `GET /api/graphs/{graphId}/verify` | Verifica a integridade de um grafo |
| `GET /api/graphs/validate/all` | Verifica todos os grafos |
| `POST /api/graphs/{graphId}/blocks` | Grava um contato; exige nome e e-mail válido |
| `GET /api/graphs/{graphId}/blocks/latest` | Último bloco |
| `GET /api/graphs/{graphId}/blocks/{hash}` | Bloco pelo hash |
| `GET /api/graphs/{graphId}/blocks/range?startHeight=0&endHeight=5` | Blocos entre duas alturas, com as pontas |
| `GET /api/graphs/{graphId}/contacts` | Lista os contatos do grafo |
| `GET /api/graphs/{graphId}/contacts/{hash}` | Contato guardado em um bloco |

## Erros

| HTTP | Quando |
|---|---|
| 400 | Dados inválidos, grafo que já existe, ou `InvalidArgument` do ledger |
| 404 | Grafo ou bloco inexistente, bloco sem contato, ou `NotFound` do ledger |
| 502 | O ledger respondeu com outra falha |
| 503 | Ledger fora do ar (`Unavailable`) |
| 504 | O ledger não respondeu no prazo (`DeadlineExceeded`) |

Depois de um 504 em um `POST`, consulte antes de repetir: o ledger pode ter gravado o bloco.

## Decisões

- **REST na frente do gRPC.** Navegador, `curl` e Swagger falam com a API sem precisar do `.proto` nem de um cliente gRPC. A validação do contato também fica aqui, porque o ledger aceita qualquer texto.
- **Cliente falso nos testes.** O `FakeLedgerClient` substitui só o cliente gRPC gerado; rotas, validação e tratamento de erro são os reais. Assim os testes rodam sem servidor e conseguem simular o ledger fora do ar. O custo é que eles não percebem se o servidor real mudar de comportamento.

## Limitações

- **Sem autenticação.** Quem alcança a API lê e grava tudo.
- **Sem TLS** entre a API e o ledger.
- **O `verify` confere a cadeia que o ledger carregou ao iniciar.** Uma alteração feita direto no disco só aparece depois que ele reinicia, e quem reescrever a cadeia inteira não é detectado.
- **O ledger não apaga dados.** Contato é dado pessoal, e isso conflita com o direito de exclusão da LGPD. **Não use com dados reais.**

## Licença

[MIT](LICENSE).
