namespace TrainingDiary.Client;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try { Run(); }
        catch (DiaryApiException error)
        {
            MessageBox.Show(error.Message, "Дневник тренировок", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void Run()
    {
        using var api = new DiaryApi();
        var restore = true;
        while (true)
        {
            using var signIn = new SignInForm(api, restore);
            restore = false;
            if (signIn.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            using var diary = new DiaryForm(api, signIn.Login);
            var result = diary.ShowDialog();
            if (result != DialogResult.Retry)
            {
                return;
            }
        }
    }
}
