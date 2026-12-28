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

Não escreva a senha na linha do comando: ela é pedida duas vezes e não aparece na tela. Para desistir, aperte Enter sem digitar a senha ou Ctrl+C. Use o terminal do Windows ou o do VS Code: no Git Bash, a senha pode aparecer, e o comando avisa quando isso vai acontecer.

Para trocar a senha, inclusive se você a esqueceu, com a API parada, rode e responda às perguntas. Se ela estiver aberta em outro terminal, acrescente `--no-build` depois de `run`:

```
dotnet run --project src/Crimo.Api -- trocar-senha
```

A senha nova é pedida duas vezes e não aparece na tela. A troca encerra todas as sessões abertas, em todos os aparelhos, e também o bloqueio por tentativas erradas. Para desistir, aperte Enter sem digitar a senha ou Ctrl+C. Use o terminal do Windows ou o do VS Code: o comando recusa senha escrita na mesma linha ou vinda de um arquivo, e no Git Bash ele pode não funcionar.

### Conversar como um cliente fictício

Nenhuma mensagem sai do computador: o WhatsApp e a IA são simulados. Só na primeira vez, na pasta `api`, invente um segredo, que assina as mensagens recebidas:

```
dotnet user-secrets set "WhatsApp:AppSecret" "<um texto qualquer>" --project src/Crimo.Api
```

Com a API rodando em outro terminal, comece a conversa e responda às perguntas. O cliente e as mensagens aparecem no sistema, e a IA simulada responde em alguns segundos. Ela conhece só algumas frases, como "oi", "quanto custa" com o nome de um imóvel cadastrado e "me chama daqui a 2 meses"; o resto vai para o corretor, e aí ela para de responder:

```
dotnet run --no-build --project src/Crimo.Api -- simular-cliente
```

Enquanto o WhatsApp e a IA forem simulados, a API só inicia em desenvolvimento. Sem `WhatsApp:AppSecret`, ela recusa com 401 toda mensagem recebida. O `WhatsApp:VerifyToken` só será usado para registrar o endereço na Meta. Lá, ligue o número ao corretor antes de ativar o recebimento: mensagem para número desconhecido não é guardada.

### Rodar os testes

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

## Automação de testes

Percorre os fluxos completos de fora, como o corretor faria, com o WhatsApp e a IA simulados. Usa só o banco `crimo_test`, que precisa estar com as tabelas criadas: rodar os testes da API já faz isso. Feche antes a API, porque a automação abre a dela.

```
cd automation
npm ci
npm test
```

`npm test` compila a API e a tela antes de testar. Se nada mudou nelas, `npm run test:only` é mais rápido.

## Validação no GitHub

A cada envio, o GitHub compila, testa a API e a tela, roda a automação, confere a formatação e procura senhas no histórico. O resultado aparece na aba **Actions**.
