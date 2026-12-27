# crimo

CRM imobiliário com atendimento pelo WhatsApp. Em desenvolvimento, só com dados fictícios.

## API

Requisito: SDK do .NET 10.

```
cd api
dotnet run --project src/Crimo.Api
```

A API abre em `http://localhost:5080`. Para saber se está no ar, acesse `http://localhost:5080/health`: a resposta é `Healthy`.

Para rodar os testes, ainda na pasta `api`:

```
dotnet test --solution Crimo.slnx
```
