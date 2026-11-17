# 🌱 AgroScan

**Diagnóstico de pragas e doenças em hortaliças com Inteligência Artificial.**

O AgroScan é uma aplicação web multiplataforma (PWA) em que o produtor fotografa uma planta, recebe um diagnóstico gerado por IA e acompanha o tratamento passo a passo até a conclusão.

Trabalho de Conclusão de Curso (TCC) do curso **Técnico em Desenvolvimento de Sistemas integrado ao Ensino Médio**, da **ETEC Ferrucio Humberto Gazzetta** (Centro Paula Souza), Nova Odessa, 2026.

- **Título completo:** _AgroScan: Sistema Multiplataforma para Diagnóstico de Pragas e Doenças em Hortaliças utilizando Inteligência Artificial_
- **Orientador:** Lucas Serafim Parizotto
- **Coorientadora:** Gislaine Fernanda Giubbina Araujo

---

## Sumário

- [Problema e objetivo](#problema-e-objetivo)
- [Pesquisa de campo](#pesquisa-de-campo)
- [Funcionalidades](#funcionalidades)
- [Tecnologias](#tecnologias)
- [Arquitetura](#arquitetura)
- [Como a IA é usada](#como-a-ia-é-usada)
- [Banco de dados](#banco-de-dados)
- [API](#api)
- [Segurança](#segurança)
- [Como executar](#como-executar)
- [Configuração](#configuração)
- [Deploy](#deploy)
- [Estrutura do repositório](#estrutura-do-repositório)
- [Limitações](#limitações)
- [Equipe](#equipe)

---

## Problema e objetivo

A agricultura familiar enfrenta dificuldade de acesso a ferramentas de diagnóstico acessíveis e práticas. A demora na identificação de pragas e doenças leva a decisões inadequadas, perdas de produção e uso excessivo de agrotóxicos, com impacto na saúde, no meio ambiente e na sustentabilidade da atividade.

**Objetivo geral:** desenvolver uma aplicação com Inteligência Artificial que auxilie horticultores familiares e de pequeno e médio porte na identificação precoce de pragas e doenças em hortaliças, contribuindo para reduzir perdas produtivas e o uso de agrotóxicos.

**Objetivos específicos:**

- Mostrar como a IA pode auxiliar no diagnóstico precoce de pragas e doenças.
- Ampliar o acesso ao conhecimento tecnológico no meio rural com uma ferramenta digital interativa.
- Incentivar o monitoramento da saúde das plantações e decisões mais assertivas de manejo.
- Evidenciar os impactos do uso excessivo de agrotóxicos e como a tecnologia ajuda a reduzi-los.
- Mudar a percepção dos agricultores sobre o uso de tecnologia no campo.

## Pesquisa de campo

Pesquisa exploratória de abordagem quantitativa, feita com questionário de 14 perguntas no Google Forms (29/05 a 12/06/2026), com **144 respostas**.

| Resultado | Valor |
|---|---|
| Consomem hortaliças com frequência | 79,8% |
| Têm capacidade limitada ou nula de identificar doenças em hortaliças | ~95% |
| Desconhecem os riscos do uso excessivo de agrotóxicos | +77% |
| Consideram importante reduzir agrotóxicos | 95,8% |
| Acreditam que a IA pode ajudar na identificação de pragas e doenças | 96,5% |
| Confiariam em um app de análise de imagens | 95,2% |
| Usariam (ou possivelmente usariam) um app gratuito | 86,1% |
| Nunca usaram aplicativo do tipo | 87,5% |

## Funcionalidades

- **Diagnóstico por foto:** envia a imagem da hortaliça (com contexto opcional: estágio, clima, sintomas, tratamentos anteriores) e recebe tipo do problema, agente causador, confiança, gravidade, risco de propagação, tratamento ecológico/químico e prevenção.
- **Identificação de hortaliça:** reconhece a espécie pela foto e preenche automaticamente a ficha cadastral.
- **Catálogo de hortaliças:** cadastro, edição e exclusão, com dados de cultivo (ciclo, germinação, colheita, espaçamento, clima, temperatura, pH, irrigação, adubação, pragas e doenças principais) e imagem.
- **Acompanhamento de tratamento:** etapas com checklist, início, conclusão e reabertura, além de fotos de evolução.
- **Histórico e dashboard:** consultas anteriores, estatísticas por tipo e gravidade, alertas críticos (gráficos em Chart.js) e tratamentos ativos.
- **Alertas climáticos:** a partir do CEP do usuário (ViaCEP) e da previsão do tempo (Open-Meteo), o dashboard sinaliza condições de risco ao plantio, como geada, chuva intensa ou calor excessivo; o clima recente também entra como contexto do diagnóstico.
- **Relatórios:** PDF do diagnóstico enviado por e-mail ou mensagem pronta para WhatsApp.
- **Assistente (chat):** conversas com sessões persistentes, que também explicam o uso do sistema.
- **Chave de IA própria:** o usuário pode cadastrar a própria chave do Gemini (armazenada criptografada).
- **PWA:** instalável no celular, com tema claro/escuro e service worker.

## Tecnologias

| Camada | Tecnologia |
|---|---|
| Backend | ASP.NET Core Web API (.NET 10, C#) |
| Frontend | HTML, CSS e JavaScript puro (PWA com manifest e service worker) |
| Banco de dados | SQL Server / Azure SQL (`Microsoft.Data.SqlClient`) |
| IA (visão) | Google Gemini API (família Flash) |
| IA (chat) | Groq API (`openai/gpt-oss-20b`) |
| Autenticação | JWT Bearer + refresh tokens, BCrypt |
| Relatórios | QuestPDF (PDF) e Brevo (e-mail transacional) |
| Gráficos | Chart.js |
| APIs externas | ViaCEP (localização por CEP) e Open-Meteo (clima) |
| Documentação da API | Swagger / Swashbuckle |
| CI/CD e hospedagem | GitHub Actions + Azure Web App |

## Arquitetura

```
┌────────────────────┐        HTTPS / JSON        ┌───────────────────────────┐
│  Frontend (PWA)    │ ─────────────────────────▶ │  ASP.NET Core Web API     │
│  wwwroot/ (HTML,   │ ◀───────────────────────── │  Controllers + Services   │
│  CSS, JS)          │                            └──────┬──────────┬─────────┘
└────────────────────┘                                   │          │
                                                         ▼          ▼
                                              ┌──────────────┐  ┌────────────────────┐
                                              │ SQL Server / │  │ APIs externas      │
                                              │ Azure SQL    │  │ Gemini · Groq ·    │
                                              └──────────────┘  │ Brevo              │
                                                                └────────────────────┘
```

O próprio backend serve o frontend estático (`wwwroot`), então a aplicação roda como um único processo.

## Como a IA é usada

- **Diagnóstico e identificação** usam o Gemini com imagem + prompt estruturado. O prompt (`PromptService`) traz uma base de conhecimento abreviada de doenças fúngicas, bacterianas, viroses, pragas e deficiências nutricionais, e exige resposta em JSON.
- Para **economizar tokens**, o prompt usa siglas (ex.: `DF` = Doença Fúngica, `bx/md/al` = baixa/média/alta) que o servidor **expande** antes de devolver ao frontend e gravar no banco.
- A resposta deve citar a **fonte técnica** (prioridade: Embrapa) e, quando a confiança é inferior a 95%, inclui **recomendação para consultar um agrônomo**.
- Com chave do próprio usuário, o sistema **descobre os modelos Flash disponíveis** (`GeminiModelos`, com cache de 6 h) e tenta em ordem, com fallback, timeout de 45 s e tratamento de chave inválida e limite de uso.
- O **chat** usa a Groq e mantém o histórico de cada sessão no banco.

> ⚠️ O diagnóstico é um **apoio à decisão** e não substitui a avaliação de um engenheiro agrônomo.

## Banco de dados

O script completo está em [`agr vai/banco/banco.txt`](agr%20vai/banco/banco.txt).

| Tabela | Finalidade |
|---|---|
| `Usuarios` | Conta do usuário (CPF, nome, hash da senha, localização, chave Gemini criptografada) |
| `Hortalicas` | Catálogo de hortaliças e ficha de cultivo (com imagem) |
| `Diagnosticos` | Resultado de cada análise, status e passos do tratamento |
| `TratamentoEtapas` | Checklist de etapas do tratamento |
| `TratamentoFotos` | Fotos de acompanhamento |
| `ChatSessoes` / `ChatMensagens` | Conversas com o assistente |
| `RefreshTokens` | Tokens de renovação de sessão |
| `AuditLog` | Registro de ações, modelo de IA usado e tokens |

## API

A documentação interativa fica em `/swagger` (apenas em ambiente Development). Rotas protegidas exigem `Authorization: Bearer <token>`.

| Grupo | Rotas principais |
|---|---|
| Autenticação | `POST /api/auth/cadastrar`, `login`, `refresh`, `logout` |
| Diagnóstico | `POST /api/diagnostico/diagnosticar`, `diagnosticar-arquivo`, `identificar`, `identificar-arquivo`, `salvar`, `salvar-hortalica`; `GET historico`, `dashboard`, `estatisticas` |
| Hortaliças | `GET/POST /api/hortalicas`, `GET/PUT/DELETE /api/hortalicas/{id}`, imagem em `/api/hortalicas/{id}/imagem` |
| Tratamento | `GET /api/tratamento/{id}`, `POST {id}/iniciar`, `PUT etapa/{etapaId}`, `POST {id}/concluir`, `POST {id}/reabrir`, fotos em `{id}/fotos` |
| Relatórios | `POST /api/relatorio/enviar-email`, `POST /api/relatorio/link-whatsapp` |
| Chat | `GET/POST /api/chat/sessoes`, `GET/DELETE /api/chat/sessoes/{id}`, `POST /api/chat/sessoes/{id}/mensagens` |
| Usuário | `GET/PUT/DELETE /api/usuario/me`, `GET/PUT/DELETE /api/usuario/gemini-key` |

## Segurança

- Senhas com **BCrypt** (work factor 12).
- **JWT** com expiração de 60 min e **refresh token** de 7 dias, com revogação.
- Chave Gemini do usuário criptografada com **AES-GCM** (`CryptoService`).
- Login por CPF e senha; rotas protegidas por `[Authorize]`.
- Projeto considera os princípios da **LGPD** (finalidade, consentimento, retenção e exclusão de dados, controle de acesso e compartilhamento de imagens com serviços externos); o usuário pode excluir a própria conta (`DELETE /api/usuario/me`).
- Segredos fora do repositório (`appsettings.Development.json` está no `.gitignore`).
- Limite de upload de 15 MB.

## Como executar

### Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- SQL Server (local) ou Azure SQL
- Chaves de API: Gemini (obrigatória para diagnóstico), Groq (chat) e Brevo (e-mail, opcional)

### Passo a passo

```bash
# 1. Clonar
git clone https://github.com/<seu-usuario>/AgroScan.git
cd AgroScan

# 2. Criar o banco: execute "agr vai/banco/banco.txt" no SQL Server

# 3. Configurar segredos (veja a próxima seção)

# 4. Rodar
cd "agr vai/AgroScan/AgroScan"
dotnet run --launch-profile https
```

Acesse `https://localhost:7238` (aplicação) e `https://localhost:7238/swagger` (API).

## Configuração

Crie `appsettings.Development.json` na pasta do projeto (já ignorado pelo Git) ou use `dotnet user-secrets`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=AgroScan;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Gemini": { "ApiKey": "SUA_CHAVE_GEMINI" },
  "Groq": { "ApiKey": "SUA_CHAVE_GROQ" },
  "Security": { "ChaveCriptografia": "CHAVE_ALEATORIA_FORTE" },
  "Brevo": {
    "ApiKey": "SUA_CHAVE_BREVO",
    "RemetenteEmail": "seu-email@dominio.com",
    "RemetenteNome": "AgroScan"
  },
  "Jwt": { "SecretKey": "GERE_UMA_CHAVE_ALEATORIA_COM_NO_MINIMO_32_CARACTERES" }
}
```

| Chave | Descrição |
|---|---|
| `Gemini:ApiKey` | Chave do servidor para diagnóstico e identificação |
| `Gemini:Model` | Modelo padrão (`gemini-2.5-flash`) |
| `Gemini:ExigirChaveUsuario` | Se `true`, cada usuário precisa cadastrar a própria chave |
| `Groq:ApiKey` / `Groq:Model` | Chat do assistente |
| `Security:ChaveCriptografia` | Chave para criptografar a chave Gemini dos usuários |
| `Brevo:*` | Envio de relatório por e-mail |
| `Jwt:*` | Emissor, audiência, segredo e tempos de expiração |

> A connection string padrão do repositório usa Azure SQL com autenticação **Active Directory Default**. Para rodar localmente, substitua como no exemplo acima.

## Deploy

O workflow [`.github/workflows/main_agroscan.yml`](.github/workflows/main_agroscan.yml) compila, publica e faz deploy no **Azure Web App** a cada push na branch `main`. As credenciais ficam em *GitHub Secrets* e as chaves de API em *Configuration* do App Service.

## Estrutura do repositório

```
AgroScan/
├── .github/workflows/          # CI/CD (Azure Web App)
└── agr vai/
    ├── banco/banco.txt         # Script SQL
    └── AgroScan/AgroScan/
        ├── Controllers/        # Endpoints da API
        ├── Models/             # Entidades e DTOs
        ├── Services/           # IA (prompts, modelos), JWT, criptografia, PDF, e-mail
        ├── wwwroot/            # Frontend (HTML, css/, js/, imagens/, manifest, service worker)
        ├── Program.cs          # Configuração da aplicação
        └── appsettings.json    # Configuração base (sem segredos)
```

## Limitações

- O diagnóstico por imagem depende da qualidade da foto e do modelo de IA; não é laudo técnico.
- A base de conhecimento do prompt é resumida e focada em hortaliças comuns no Brasil.
- O uso da API gratuita do Gemini está sujeito a limites de cota.
- Funciona online (o service worker mantém apenas o *shell* para fallback offline).

## Documentação

A documentação completa do TCC (fundamentação teórica, metodologia, requisitos funcionais e não funcionais, diagramas UML e ER, cronograma, resultados da pesquisa e telas do sistema) acompanha o projeto: _Documentação TCC AgroScan_ (PDF).

## Equipe

| Nome | 
|---|
| Mateus Carlos dos Santos Romano |
| Pedro Agostinho Carrero |
| Talita de Assis Godoy |

**Orientador:** Lucas Serafim Parizotto · **Coorientadora:** Gislaine Fernanda Giubbina Araujo

ETEC Ferrucio Humberto Gazzetta, Nova Odessa, 2026.
