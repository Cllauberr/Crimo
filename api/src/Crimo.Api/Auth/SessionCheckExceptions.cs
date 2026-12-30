namespace Crimo.Api.Auth;

/// <summary>Só para <c>/health</c>: a rota responde como se ninguém tivesse entrado, sem conferir a sessão no banco.</summary>
public sealed class IgnoresSession;

/// <summary>
/// Só para sair da conta: com o banco fora do ar, a sessão é aceita sem conferência.
/// Não use em rota que leia ou grave dados, porque a sessão pode já ter sido encerrada. A saída só grava o carimbo
/// de segurança, e o próprio comando confere se a sessão ainda vale.
/// </summary>
public sealed class AcceptsSessionWithoutDatabase;
