// Lance le build WebGL dans l'éditeur ouvert (unity build refuse --execute-method quand l'éditeur est ouvert).
public static class RunWebGLBuild
{
    public static string Go()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = WebGLBuild.Run("docs");
        var s = r.summary;
        return $"{s.result} wall={sw.Elapsed.TotalSeconds:F0}s report={s.totalTime.TotalSeconds:F0}s size={s.totalSize} errors={s.totalErrors} warnings={s.totalWarnings}";
    }
}
