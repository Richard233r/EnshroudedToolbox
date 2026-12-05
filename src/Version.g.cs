namespace ItemViewer
{
    internal static class AppVersion
    {
        internal const string Number = "1.0.0";
        internal const string AssemblyNumber = "1.0.0.0";
        internal static string Label(bool english) { return (english ? "Enshrouded Toolbox" : "雾锁王国工具箱") + " " + Number; }
        internal static string Label(string language) { return Label(language == "en-US"); }
    }
}