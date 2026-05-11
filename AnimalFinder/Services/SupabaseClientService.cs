using Supabase;
using System;
using System.Configuration;          // ← обязательно добавь этот using
using System.Threading.Tasks;

public class SupabaseClientService
{
    private static SupabaseClientService _instance;
    public static SupabaseClientService Instance => _instance ??= new SupabaseClientService();
    private Client _client;
    private SupabaseClientService() { }

    public async Task Initialize()
    {
        // Читаем из App.config
        var url = ConfigurationManager.AppSettings["SupabaseUrl"];
        var key = ConfigurationManager.AppSettings["SupabaseAnonKey"];

        // Проверяем, что значения не пустые
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "Не найдены SupabaseUrl или SupabaseAnonKey в файле App.config. " +
                "Добавьте их в раздел <appSettings>.");
        }

        var options = new SupabaseOptions
        {
            AutoConnectRealtime = false
        };

        _client = new Client(url, key, options);
        await _client.InitializeAsync();
    }

    public Supabase.Client Client => _client;
}