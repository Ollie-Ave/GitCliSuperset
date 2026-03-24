namespace OllieAve.GitCliSuperset.Console.Interfaces;

public interface ICommitCommand
{
    int Commit(bool debug, bool nonInteractive);
}
