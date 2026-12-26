using SmTurn.Licensing;
using SmTurn.Support;

namespace SmTurn
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            AppPaths.EnsureDataDir();
            FileAssociation.Register();

            if (!LicenseClient.EnsureLicensed())
                return;

            using (var splash = new FrmSplash())
                splash.ShowDialog();

            var main = new Form1();
            LicenseClient.StartSession(main);

            // Destek + güncelleme
            SupportClient.Configure(
                serverUrl: LicenseClient.ServerUrl,
                licenseKey: LicenseClient.LicenseKey,
                machineId: LicenseClient.MachineId,
                customer: LicenseClient.Customer);
            SupportBubble.Attach(main);
            SupportClient.Start();

            main.Shown += async (_, _) =>
            {
                await Task.Delay(1500);
                await UpdateClient.CheckAsync(main, silentIfNone: true);
            };

            Application.Run(main);

            SupportClient.Stop();
            LicenseClient.EndSession();
        }
    }
}
