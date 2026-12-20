using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace CodeReviewerAI.Plugins;

public class ProjectStructurePlugin(IOptions<ProjectConfig> config, ReviewSearchService reviewSearchService)
{
    private readonly string _projectRoot = config.Value.ProjectPath;

    [KernelFunction("get_project_structure")]
    [Description("Получение структуры проекта.")]
    public string GetProjectStructure()
    {
        Console.WriteLine("Получение директории");
        if (!Directory.Exists(_projectRoot))
        {
            return "Ошибка: Директория не существует";
        }

        var patterns = new[] {"*.rs", "*.toml"};

        var files = patterns.SelectMany(pattern =>
        {
            return Directory.EnumerateFiles(_projectRoot, pattern, SearchOption.AllDirectories)
                .Select(x => Path.GetRelativePath(_projectRoot, x))
                .Where(x => !x.StartsWith("target" + Path.DirectorySeparatorChar) && !x.StartsWith(".git"));
        });

        return string.Join(Environment.NewLine, files);
    }

    [KernelFunction("read_file")]
    [Description("Чтение текстового содержимого файла")]
    public async Task<string> ReadFileAsync(
        [Description("Относительный путь к файлу внутри проекта")]
        string relativeFilePath)
    {
        Console.WriteLine($"Чтение файла {relativeFilePath}");
        var fullPath = Path.GetFullPath(Path.Combine(_projectRoot, relativeFilePath));

        if (!fullPath.StartsWith(_projectRoot))
        {
            return "Доступ запрещен";
        }

        if (!File.Exists(fullPath))
        {
            return "Файл не существует";
        }

        return await File.ReadAllTextAsync(fullPath);
    }

    [KernelFunction("search_past_reviews")]
    [Description("Поиск уже учтенных замечаний")]
    public async Task<string> SearchPastReview([Description("Описание найденного замечания")] string searchQuery)
    {
        Console.WriteLine("Поиск уже учтенных замечаний");

        var results = await reviewSearchService.SearchAsync(searchQuery);

        var stringBuilder = new StringBuilder();
        stringBuilder.AppendLine("Найденные отчеты: ");
        foreach (var issuePart in results)
        {
            stringBuilder.AppendLine("------------");
            stringBuilder.AppendLine(issuePart.Item1.Content);
            stringBuilder.AppendLine($"Rank: {issuePart.Item2}");
            stringBuilder.AppendLine("------------");
        }

        return stringBuilder.ToString();
    }
}