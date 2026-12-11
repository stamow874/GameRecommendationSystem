
using System.Net.Http.Json;
using Hrumka.DesktopTracker.Security;

namespace Hrumka.DesktopTracker.Services;

public class TrackerConnectionService
{
    private readonly HttpClient _httpClient;
    private readonly TokenStorage _tokenStorage;

    public TrackerConnectionService(
        HttpClient httpClient,
        TokenStorage tokenStorage)
    {
        _httpClient = httpClient;
        _tokenStorage = tokenStorage;
    }

    public async Task EnsureConnectedAsync()
    {
        var existingToken = _tokenStorage.GetToken();

        if (!string.IsNullOrWhiteSpace(existingToken))
        {
            Console.WriteLine("Desktop Tracker вече е свързан с Хрумка.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine("======================================");
        Console.WriteLine("          СВЪРЗВАНЕ С ХРУМКА");
        Console.WriteLine("======================================");
        Console.WriteLine();
        Console.WriteLine("Отвори Хрумка и генерирай код за свързване.");
        Console.WriteLine("Кодът е валиден 5 минути.");
        Console.WriteLine();

        while (true)
        {
            Console.Write("Въведи 8-цифрения код: ");

            var code = Console.ReadLine()?.Trim();

            if (string.IsNullOrWhiteSpace(code))
            {
                Console.WriteLine("Не е въведен код. Tracker ще стартира без връзка.");
                return;
            }

            if (code.Length != 8 || !code.All(char.IsDigit))
            {
                Console.WriteLine("Кодът трябва да съдържа точно 8 цифри.");
                continue;
            }

            try
            {
                var request = new ConnectRequest
                {
                    Code = code,
                    DeviceName = Environment.MachineName
                };

                var response = await _httpClient.PostAsJsonAsync(
                    "api/desktop-tracker/connect",
                    request);

                var result = await response.Content
                    .ReadFromJsonAsync<ConnectResponse>();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine(
                        result?.Message ??
                        "Свързването беше неуспешно. Провери кода и опитай отново.");

                    continue;
                }

                if (string.IsNullOrWhiteSpace(result?.Token))
                {
                    Console.WriteLine("Сървърът не върна валиден токен.");
                    continue;
                }

                _tokenStorage.SaveToken(result.Token);

                Console.WriteLine();
                Console.WriteLine("Устройството е свързано успешно с Хрумка.");
                Console.WriteLine("Токенът е запазен защитено в Windows.");
                Console.WriteLine();

                return;
            }
            catch (HttpRequestException)
            {
                Console.WriteLine("Не може да се достигне Хрумка.");
                Console.WriteLine("Провери дали основният проект работи и опитай отново.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Възникна грешка: {ex.Message}");
                return;
            }
        }
    }

    private sealed class ConnectRequest
    {
        public string Code { get; set; } = string.Empty;

        public string DeviceName { get; set; } = string.Empty;
    }

    private sealed class ConnectResponse
    {
        public string? Token { get; set; }

        public string? Message { get; set; }
    }
}
