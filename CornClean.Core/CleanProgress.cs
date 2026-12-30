
namespace CornSystems.CornClean
{
    public readonly record struct cleanProgress(string targetName, int done, int total, long bytes);
}
