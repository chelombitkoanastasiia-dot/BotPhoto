using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;


internal class Program
{
    private static HttpClient httpClient = new();
    private static string apiUrlBase = "https://localhost:7090";
    public static async Task Main(string[] args)
    {
        using var cts = new CancellationTokenSource();
        var bot = new TelegramBotClient("8756962734:AAF9CWPIlhoPTdIn5WaAWu1zkqLfRAcrpek", cancellationToken: cts.Token);
        var me = await bot.GetMe();
        bot.OnMessage += OnMessage;

        Console.WriteLine($"@{me.Username} is running... Press Enter to terminate");
        Console.ReadLine();
        cts.Cancel();

        async Task OnMessage(Message msg, UpdateType type)
        {
            try
            {
                if (msg.Text is null) return;

                var response = await httpClient.GetAsync($"{apiUrlBase}/Photo?query={msg.Text}");
                if (response == null)
                {
                    await bot.SendMessage(msg.Chat.Id, "Помилка API");
                }

                else
                {
                    string json = await response.Content.ReadAsStringAsync();

                    var result = JsonSerializer.Deserialize<List<string>>(json);

                    foreach (var photoUrl in result)
                    {
                        Console.WriteLine(photoUrl);
                        using var imageResponse = await httpClient.GetAsync(photoUrl);
                        if (!imageResponse.IsSuccessStatusCode)
                            continue;

                        await using var imageStream = await imageResponse.Content.ReadAsStreamAsync();

                        await bot.SendPhoto(
                            chatId: msg.Chat.Id,
                            photo: InputFile.FromStream(imageStream, "photo.jpg")
                        );
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                throw;
            }
           
        }
    }
}