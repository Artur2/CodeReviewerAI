using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Polly;
using Polly.Retry;

namespace CodeReviewerAI;

public sealed class AuditService(
    Kernel kernel,
    IChatCompletionService chatCompletionService,
    IOptions<ProjectConfig> options,
    ReviewSearchService reviewSearchService)
{
    public async Task RunAuditAsync()
    {
        var cancellationTokenSource = new CancellationTokenSource();
        var retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<Exception>(),
                MaxRetryAttempts = options.Value.CallRetryCount,
                Delay = TimeSpan.FromSeconds(5),
                BackoffType = DelayBackoffType.Exponential, // 2s, 4s, 8s
                UseJitter = true, // Adds randomness to prevent synchronized retry spikes
                OnRetry = args =>
                {
                    Console.WriteLine(
                        $"Retry #{args.AttemptNumber} after {args.RetryDelay.TotalSeconds}s due to: {args.Outcome.Exception?.Message}");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        var reportsDirectory = Path.Join(options.Value.ProjectPath, "reports");
        var files = Directory.EnumerateFiles(reportsDirectory, "*.md", SearchOption.AllDirectories);

        foreach (var file in files)
        {
            var data = await File.ReadAllTextAsync(file, cancellationTokenSource.Token);
            await reviewSearchService.IndexAsync(file, data);
        }

        var settings = new OpenAIPromptExecutionSettings()
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };

        await retryPipeline.ExecuteAsync(async cancellationToken =>
        {
            var chatHistory = new ChatHistory();
            chatHistory.AddSystemMessage("Ты - Senior Rust-разработчик.");

            chatHistory.AddUserMessage(
                @"
                Проведи аудит проекта, который является Windows-Service и занимается обновлением сертификатов IIS. 
                Составь отчет о найденых утечках памяти, сформируй табличный отчет, с примерами кода.
                Так же проверь ненужные .clone(), .unwrap(), импорты и пометь их как low level правки.  
                Так же предлагай решения в виде кода.
                По каждому замечанию ищи совпадения в прошлых ревью. Если были, улучши, либо оставь как есть, но пометь как дубликат.
                Используй таблицы и указывай строки, где были замечания.
                Используй формат следующий: 
                1. Заголовок с наименованием замечания (уровень)
                2. Описание замечания
                3. Код до
                4. Код после
                Отчет должен быть кратким. Не нужны сводные таблицы.
                Ничего лишнего, кроме описанного выше формата.
                Сохрани результат в markdown.
                Отправь уведомление по завершению аудита и сохранения результата.");

            var response =
                await chatCompletionService.GetChatMessageContentsAsync(chatHistory, executionSettings: settings,
                    kernel, cancellationToken);

            foreach (var chatMessageContent in response)
            {
                Console.WriteLine(chatMessageContent.Content ?? "Получен пустой ответ");
            }
        }, cancellationTokenSource.Token);
    }
}