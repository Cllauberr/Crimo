namespace Crimo.Api.Auth;

/// <summary>
/// Palavras que costumam ser a base de senhas no Brasil, sem acento. Lista própria e curta: ela não pretende ter
/// toda senha vazada, e sim o que alguém tentaria primeiro.
/// </summary>
public static class CommonPasswordWords
{
    public static readonly string[] All =
    [
        "senha", "senhas", "segredo", "secreto", "secreta", "seguro", "segura", "acesso", "acessar", "entrar",
        "entrada", "mudar", "trocar", "nova", "novo", "minha", "meu", "usuario", "administrador", "admin",
        "administrator", "root", "user", "login", "password", "passwd", "pass", "master", "mestre", "default",
        "guest", "changeme", "welcome", "bemvindo", "letmein", "trustno", "secret", "teste", "testando",
        "test", "exemplo", "sistema", "computador", "internet", "conta", "casa", "vida", "amor", "amores",
        "amizade", "familia", "mamae", "papai", "filho", "filha", "irmao", "irma", "bebe", "voce", "euteamo",
        "teamo", "saudade", "felicidade", "feliz", "sucesso", "vitoria", "vencedor", "campeao", "dinheiro",
        "trabalho", "empresa", "brasil", "brasileiro", "deus", "jesus", "cristo", "senhor", "maria", "jose",
        "joao", "ana", "paulo", "pedro", "lucas", "gabriel", "rafael", "daniel", "carlos", "antonio",
        "francisco", "fernando", "felipe", "bruno", "marcos", "mateus", "matheus", "juliana", "mariana",
        "camila", "amanda", "fernanda", "leticia", "larissa", "beatriz", "flamengo", "corinthians",
        "palmeiras", "vasco", "santos", "gremio", "cruzeiro", "botafogo", "fluminense", "internacional",
        "atletico", "bahia", "futebol", "fortaleza", "ceara", "crateus", "saopaulo", "cachorro", "cachorra",
        "gato", "gata", "gatinho", "gatinha", "leao", "tigre", "aguia", "estrela", "princesa", "principe",
        "anjo", "flor", "borboleta", "chocolate", "banana", "pipoca", "batata", "janeiro", "fevereiro",
        "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
        "corretor", "corretora", "imovel", "imoveis", "imobiliaria", "cliente", "vendas", "crm", "whatsapp",
        "google", "gmail", "hotmail", "outlook", "yahoo", "facebook", "instagram", "celular", "iloveyou",
        "love", "dragon", "monkey", "football", "baseball", "princess", "sunshine", "shadow", "superman",
        "batman", "pokemon", "naruto", "starwars", "freedom", "michael", "jordan", "charlie", "ashley",
        "hello", "computer", "killer", "summer", "winter",
    ];
}
