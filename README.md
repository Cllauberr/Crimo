# crimo

CRM imobiliário com atendimento pelo WhatsApp. Em desenvolvimento, só com dados fictícios.

## API

Requisitos: SDK do .NET 10 e PostgreSQL.

### Banco de dados, só na primeira vez

1. No pgAdmin, conectado como administrador, crie o usuário e os dois bancos. Troque `<senha>` por uma senha sua:

```sql
create role crimo_app login password '<senha>';
create database crimo_dev owner crimo_app;
create database crimo_test owner crimo_app;
```

2. Na pasta `api`, guarde a conexão fora do repositório e crie as tabelas:

```
dotnet user-secrets set "ConnectionStrings:Crimo" "Host=localhost;Database=crimo_dev;Username=crimo_app;Password=<senha>" --project src/Crimo.Api
dotnet user-secrets set "ConnectionStrings:CrimoTest" "Host=localhost;Database=crimo_test;Username=crimo_app;Password=<senha>" --project src/Crimo.Api
dotnet tool restore
dotnet ef database update --project src/Crimo.Infrastructure --startup-project src/Crimo.Api
```

### Rodar e testar

```
cd api
dotnet run --project src/Crimo.Api
```

A API abre em `http://localhost:5080`. Para saber se ela e o banco estão no ar, acesse `http://localhost:5080/health`: a resposta é `Healthy`.

Para criar o seu usuário, com a API parada, rode e responda às perguntas:

```
dotnet run --project src/Crimo.Api -- criar-corretor
```

Os testes usam só o banco `crimo_test`. Para rodar, ainda na pasta `api`:

```
dotnet test --solution Crimo.slnx
```

## Tela (PWA)

Requisito: Node.js 22.12 ou superior.

```
cd web
npm ci
npm run dev
```

A tela abre em `http://localhost:5173` e precisa da API rodando em outro terminal. Entre com o usuário criado pelo comando `criar-corretor`. Outros comandos, na mesma pasta:

| Comando | O que faz |
| --- | --- |
| `npm test` | Roda os testes |
| `npm run lint` | Procura problemas no código |
| `npm run format` | Ajusta a formatação |
| `npm run build` | Gera a versão para publicar |
| `npm run api:types` | Atualiza os tipos a partir do contrato da API, que fica fora deste repositório |

No Windows, se os testes falharem com `Vitest failed to find the current suite`, o terminal está em `d:` minúsculo. Entre na pasta com a letra maiúscula, como em `cd D:\...\web`, e rode de novo.

## Validação no GitHub

A cada envio, o GitHub compila, testa a API e a tela, confere a formatação e procura senhas no histórico. O resultado aparece na aba **Actions**.
