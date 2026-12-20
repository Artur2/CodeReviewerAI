using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace CodeReviewerAI.Plugins;

public class ProjectStructurePlugin(ProjectConfig config)
{
    private readonly string _projectRoot = config.ProjectPath;

    [KernelFunction("get_project_structure")]
    [Description("Получение структуры проекта.")]
    public string GetProjectStructure()
    {
        Console.WriteLine("Получение директории");
        if (!Directory.Exists(_projectRoot))
        {
            return "Ошибка: Директория не существует";
        }

        var files = Directory.EnumerateFiles(_projectRoot, "*.*", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(_projectRoot, x))
            .Where(x => !x.StartsWith("target" + Path.DirectorySeparatorChar) && !x.StartsWith(".git"));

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
}