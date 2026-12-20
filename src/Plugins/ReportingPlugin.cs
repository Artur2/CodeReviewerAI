using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace CodeReviewerAI.Plugins;

public class ReportingPlugin(IOptions<ProjectConfig> options)
{
    [KernelFunction("write_report")]
    [Description("Сохранение отчета в файл markdown")]
    public async ValueTask WriteReportAsMarkdown([Description("Текст отчета в формате markdown")] string report)
    {
        Console.WriteLine("Написание отчета");
        if (string.IsNullOrWhiteSpace(report))
        {
            return;
        }

        var reportsDirectory = Path.Join(options.Value.ProjectPath, "reports");

        if (!Directory.Exists(reportsDirectory))
        {
            Directory.CreateDirectory(reportsDirectory);
        }

        var path = Path.Join(reportsDirectory, $"review-report-{DateTime.UtcNow:HH-mm-ss-dd-MM-yyyy}.md");

        await File.WriteAllTextAsync(path, report);
    }

    [KernelFunction("notify_about_finish")]
    [Description("Уведомление о том, что аудит завершен")]
    public void NotifyAboutFinish()
    {
        Console.WriteLine("Вызов уведомления");
        var script = $"display notification \"Analyze finished\" with title \"RustReviwerAI - Audit\"";

        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/osascript",
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add(script);

        using var process = Process.Start(psi);
        process?.WaitForExit();

        Console.Beep();
    }
}