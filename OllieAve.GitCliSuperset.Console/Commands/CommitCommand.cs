using OllieAve.GitCliSuperset.Console.Interfaces;
using OllieAve.GitCliSuperset.Services.Git;
using OllieAve.GitCliSuperset.Services.Jira;
using OllieAve.GitCliSuperset.Services.OpenAi;
using Spectre.Console;

namespace OllieAve.GitCliSuperset.Console.Commands;

public class CommitCommand : ICommitCommand
{
    private readonly IGitService gitService;
    private readonly IJiraService jiraService;
    private readonly OpenAiService openAiService;

    public CommitCommand(
        IGitService gitService,
        IJiraService jiraService,
        OpenAiService openAiService)
    {
        this.gitService = gitService;
        this.jiraService = jiraService;
        this.openAiService = openAiService;
    }

    public int Commit(bool debug, bool nonInteractive)
    {
        if (debug)
        {
            var options = openAiService.GetOptions();

            AnsiConsole.WriteLine("Committing changes with configuration:");
            AnsiConsole.WriteLine($"{nameof(options.ApiKey)} - {options.ApiKey}");
            AnsiConsole.WriteLine($"{nameof(options.Model)} - {options.Model}");
        }

        if (nonInteractive)
        {
            return CommitNonInteractive();
        }

        int exitCode = 0;

        AnsiConsole
            .Status()
            .Start("Thinking...", ctx =>
            {
                exitCode = CommitInternal(useMarkup: true);
            });

        return exitCode;
    }

    private int CommitNonInteractive()
    {
        return CommitInternal(useMarkup: false);
    }

    private int CommitInternal(bool useMarkup)
    {
        void WriteInfo(string message) =>
            System.Console.WriteLine(useMarkup ? message : Markup.Remove(message));

        void WriteError(string message) =>
            System.Console.Error.WriteLine(useMarkup ? message : Markup.Remove(message));

        WriteInfo("Getting current branch name...");
        var result = gitService.ExecuteCommand("branch --show-current");

        if (!result.Success)
        {
            WriteError("[red]Failed to get current branch name[/]");
            return 1;
        }

        int? jiraNumber = jiraService.ParseJiraNumber(result.Output);

        if (jiraNumber == null)
        {
            WriteError("[red]Failed to get Jira issue number[/]");
            return 1;
        }

        WriteInfo("Getting Jira issue title...");
        string? jiraTitle = jiraService.GetJiraIssueTitle(jiraNumber.Value);

        WriteInfo("Generating commit message...");
        var gitDiffResult = gitService.ExecuteCommand("--no-pager diff --staged");

        if (!gitDiffResult.Success)
        {
            WriteError("[red]Failed to get changes[/]");
            return 1;
        }

        if (gitDiffResult.Output.Length == 0)
        {
            WriteError("[red]No staged changes to commit[/]");
            return 1;
        }

        string commitMessage = openAiService.GenerateCommitMessage(gitDiffResult.Output);
        string fullCommitMessage = $"{jiraService.GetProjectKey()}-{jiraNumber} - {jiraTitle}\n\n{commitMessage}";

        var commitResult = gitService.ExecuteCommand($"commit -m \"{fullCommitMessage}\"");

        if (!commitResult.Success)
        {
            WriteError("[red]Failed to commit changes[/]");
            WriteError("[red]Error:[/]");
            System.Console.Error.WriteLine(commitResult.Error);
            return 1;
        }

        WriteInfo("Changes committed successfully.");
        return 0;
    }
}
