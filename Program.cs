using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

internal class Program
{
    private static HttpClient httpClient = new();
    private static string apiUrlBase = "https://localhost:7090";

  
    private static Dictionary<long, string> userQueries = new();

    private static Dictionary<string, string> photoCache = new();

    public static async Task Main(string[] args)
    {
        using var cts = new CancellationTokenSource();

        var bot = new TelegramBotClient("8756962734:AAF9CWPIlhoPTdIn5WaAWu1zkqLfRAcrpek", cancellationToken: cts.Token);

        var me = await bot.GetMe();

        bot.OnMessage += OnMessage;
        bot.OnUpdate += OnUpdate; 

        Console.WriteLine($"@{me.Username} is running...");
        Console.ReadLine();

        cts.Cancel();

      
        async Task OnMessage(Message msg, UpdateType type)
        {
            if (msg.Text is null) return;

            var categoryKeyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "🌸 Квіти", "🐱 Коти" },
                new KeyboardButton[] { "🌊 Море", "🏔 Природа" },
                new KeyboardButton[] { "🍕 Їжа", "🏙 Місто" },
                new KeyboardButton[] { "🎲 Випадкове фото", "📁 Збережені" }
            })
            {
                ResizeKeyboard = true
            };

            var countKeyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "1", "3", "5" },
                new KeyboardButton[] { "6", "10" }
            })
            {
                ResizeKeyboard = true
            };

            if (msg.Text == "/start")
            {
                await bot.SendMessage(
                    msg.Chat.Id,
                    "Привіт 👋\nОбери категорію або введи свій запит:",
                    replyMarkup: categoryKeyboard
                );
                return;
            }

            if (msg.Text == "📁 Збережені")
            {
                var responseSaved = await httpClient.GetAsync($"{apiUrlBase}/UserPhoto?userId={msg.Chat.Id}");
                if (responseSaved.IsSuccessStatusCode)
                {
                    string jsonSaved = await responseSaved.Content.ReadAsStringAsync();
                    var savedPhotos = JsonSerializer.Deserialize<List<string>>(jsonSaved);

                    if (savedPhotos == null || savedPhotos.Count == 0)
                    {
                        await bot.SendMessage(msg.Chat.Id, "Твоя галерея порожня 📂", replyMarkup: categoryKeyboard);
                        return;
                    }

                    await bot.SendMessage(msg.Chat.Id, $"Твої збережені фото ({savedPhotos.Count} шт.):", replyMarkup: categoryKeyboard);

                    foreach (var url in savedPhotos)
                    {
                        try
                        {
                            using var imageResponse = await httpClient.GetAsync(url);

                            if (!imageResponse.IsSuccessStatusCode) continue;

                            await using var imageStream = await imageResponse.Content.ReadAsStreamAsync();

                            // Генеруємо коротке ID для видалення і кладемо в кеш
                            string shortId = Guid.NewGuid().ToString("N").Substring(0, 10);
                            photoCache[shortId] = url;

                            // Створюємо кнопку "Видалити"
                            var deleteKeyboard = new InlineKeyboardMarkup(
                                InlineKeyboardButton.WithCallbackData("❌ Видалити", $"del_{shortId}")
                            );

                            await bot.SendPhoto(
                                chatId: msg.Chat.Id,
                                photo: InputFile.FromStream(imageStream, "saved_photo.jpg"),
                                replyMarkup: deleteKeyboard
                            );
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Помилка відправки збереженого фото: {ex.Message}");
                        }
                    }
                }
                else
                {
                    await bot.SendMessage(msg.Chat.Id, "Немає збережених фото або виникла помилка.", replyMarkup: categoryKeyboard);
                }
                return;
            }
           
            string query = msg.Text;

            if (query == "🌸 Квіти") query = "flowers";
            else if (query == "🐱 Коти") query = "cats";
            else if (query == "🌊 Море") query = "sea";
            else if (query == "🏔 Природа") query = "nature";
            else if (query == "🍕 Їжа") query = "food";
            else if (query == "🏙 Місто") query = "city";
            else if (query == "🎲 Випадкове фото") query = "aesthetic";

            if (!userQueries.ContainsKey(msg.Chat.Id))
            {
                userQueries[msg.Chat.Id] = query;

                await bot.SendMessage(
                    msg.Chat.Id,
                    "Скільки фото надіслати? 📸\nОбери кнопку або введи число:",
                    replyMarkup: countKeyboard // Показуємо цифри
                );

                return;
            }

            if (!int.TryParse(msg.Text, out int count))
            {
                await bot.SendMessage(
                    msg.Chat.Id,
                    "Введи кількість фото числом, наприклад 3 або 5."
                );
                return;
            }

            if (count < 1) count = 1;
            if (count > 10) count = 10;

            query = userQueries[msg.Chat.Id];
            userQueries.Remove(msg.Chat.Id);

            // ⚡️ ФІШКА: Повертаємо головне меню ОДРАЗУ, щоб цифри не залипали
            await bot.SendMessage(
                msg.Chat.Id,
                "Шукаю фото... ⏳",
                replyMarkup: categoryKeyboard
            );

            var response = await httpClient.GetAsync($"{apiUrlBase}/Photo?query={query}");
            string json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<List<string>>(json);

            if (result == null || result.Count == 0)
            {
                await bot.SendMessage(msg.Chat.Id, "❌ Фото не знайдені");
                return;
            }

            int successCount = 0;

            
            foreach (var photoUrl in result.Take(count))
            {
                try
                {
                    using var imageResponse = await httpClient.GetAsync(photoUrl);

                    if (!imageResponse.IsSuccessStatusCode)
                        continue;

                    await using var imageStream = await imageResponse.Content.ReadAsStreamAsync();

                   
                    string shortId = Guid.NewGuid().ToString("N").Substring(0, 10);
                    photoCache[shortId] = photoUrl;

                    var inlineKeyboard = new InlineKeyboardMarkup(
                        InlineKeyboardButton.WithCallbackData("💾 Зберегти", $"save_{shortId}")
                    );

                    await bot.SendPhoto(
                        chatId: msg.Chat.Id,
                        photo: InputFile.FromStream(imageStream, "photo.jpg"),
                        caption: $"🔎 Запит: {(string.IsNullOrEmpty(query) ? "Випадкове" : query)}",
                        replyMarkup: inlineKeyboard 
                    );

                    successCount++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Не вдалося відправити фото: {ex.Message}");
                }
            }

            if (successCount > 0)
            {
                await bot.SendMessage(msg.Chat.Id, "Готово ✅");
            }
            else
            {
                await bot.SendMessage(msg.Chat.Id, "❌ Жодне фото не вдалося завантажити.");
            }
        }

        async Task OnUpdate(Update update)
        {
            if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
            {
                var callbackData = update.CallbackQuery.Data;
                var chatId = update.CallbackQuery.From.Id;

                // --- ОБРОБКА ЗБЕРЕЖЕННЯ ---
                if (callbackData != null && callbackData.StartsWith("save_"))
                {
                    string shortId = callbackData.Substring(5);

                    if (photoCache.TryGetValue(shortId, out string photoUrl))
                    {
                        var encodedUrl = Uri.EscapeDataString(photoUrl);
                        var response = await httpClient.PutAsync($"{apiUrlBase}/UserPhoto?userId={chatId}&url={encodedUrl}", null);

                        if (response.IsSuccessStatusCode)
                            await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Фото успішно збережено! 💾");
                        else
                            await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Помилка збереження на сервері ❌", showAlert: true);
                    }
                    else
                    {
                        await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Посилання застаріло ❌", showAlert: true);
                    }
                }

              
                if (callbackData != null && callbackData.StartsWith("del_"))
                {
                    string shortId = callbackData.Substring(4);

                    if (photoCache.TryGetValue(shortId, out string photoUrl))
                    {
                        var encodedUrl = Uri.EscapeDataString(photoUrl);
                        var response = await httpClient.DeleteAsync($"{apiUrlBase}/UserPhoto?userId={chatId}&url={encodedUrl}");

                        if (response.IsSuccessStatusCode)
                        {
                            await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Фото видалено! 🗑");

                            try
                            {
                                await bot.DeleteMessage(chatId, update.CallbackQuery.Message.MessageId);
                            }
                            catch { /* Ігноруємо, якщо повідомлення вже видалено */ }
                        }
                        else
                        {
                            await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Помилка видалення на сервері ❌", showAlert: true);
                        }
                    }
                    else
                    {
                        await bot.AnswerCallbackQuery(update.CallbackQuery.Id, "Кеша немає. Зроби запит 'Збережені' ще раз ❌", showAlert: true);
                    }
                }
            }
        }
    }
}