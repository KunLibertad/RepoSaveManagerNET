namespace RepoSaveManagerNET
{
    internal static class Program
    {
        public static Icon WindowIcon { get; } = LoadWindowIcon();

        private static Icon LoadWindowIcon()
        {
            // The same file supplies the executable icon and the captions of our forms.
            using Stream stream = typeof(Program).Assembly.GetManifestResourceStream("RepoSaveManagerNET.ApplicationIcon.ico")!;
            return new Icon(stream);
        }

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }
    }
}
