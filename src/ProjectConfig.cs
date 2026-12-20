namespace CodeReviewerAI;

public class ProjectConfig
{
    public string ProjectPath { get; set; } = null!;

    public int CallRetryCount { get; set; }

    public string ChatCompletionModel { get; set; } = null!;

    public string EmbeddingModel { get; set; } = null!;

    public string ApiEndpoint { get; set; } = null!;

    public int HttpCallTimeout { get; set; }
}