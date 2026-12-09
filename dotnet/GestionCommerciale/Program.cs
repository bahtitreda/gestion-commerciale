namespace GestionCommerciale;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new System.Globalization.CultureInfo("fr-FR");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new System.Globalization.CultureInfo("fr-FR");
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run(args.Length > 1 ? args[1] : "selftest.txt");
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => MessageBox.Show("Une erreur est survenue :\n\n" + e.Exception.Message, "Gestion Commerciale", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            Data.Open(Data.DefaultFolder);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible d'ouvrir la base de données :\n\n" + ex.Message, "Gestion Commerciale", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        Application.Run(new MainForm());
        return 0;
    }
}
