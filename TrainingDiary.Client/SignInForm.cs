namespace TrainingDiary.Client;

internal sealed class SignInForm : Form
{
    private readonly DiaryApi _api;
    private readonly TextBox _login = new() { MaxLength = 100, Dock = DockStyle.Fill };
    private readonly TextBox _password = new() { MaxLength = 128, Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly Button _signIn = DiaryUi.Button("Войти", primary: true);
    private readonly Button _register = DiaryUi.Button("Зарегистрироваться");
    private readonly Label _result = DiaryUi.Label(string.Empty);

    public SignInForm(DiaryApi api, bool restore = false)
    {
        _api = api;
        Text = "Дневник тренировок";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(426, 305);
        BackColor = DiaryUi.Background;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(DiaryUi.Label("Дневник тренировок", heading: true));
        layout.Controls.Add(DiaryUi.Label("Логин"));
        layout.Controls.Add(_login);
        layout.Controls.Add(DiaryUi.Label("Пароль"));
        layout.Controls.Add(_password);
        layout.Controls.Add(DiaryUi.Actions(_signIn, _register));
        _result.MaximumSize = new Size(362, 0);
        layout.Controls.Add(_result);
        Controls.Add(layout);

        AcceptButton = _signIn;
        _signIn.Click += async (_, _) => await SubmitAsync(register: false);
        _register.Click += async (_, _) => await SubmitAsync(register: true);
        if (restore) Shown += async (_, _) => await RestoreAsync();
    }

    private async Task RestoreAsync()
    {
        SetBusy(true);
        try
        {
            if (await _api.RestoreAsync() is { } login && !IsDisposed)
            {
                _login.Text = login;
                DialogResult = DialogResult.OK;
            }
        }
        catch (DiaryApiException error) { _result.Text = error.Message; }
        finally { if (!IsDisposed) SetBusy(false); }
    }

    private void SetBusy(bool busy) =>
        _signIn.Enabled = _register.Enabled = _login.Enabled = _password.Enabled = !busy;

    public string Login => _login.Text.Trim();

    private async Task SubmitAsync(bool register)
    {
        var login = Login;
        var password = _password.Text;
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            _result.Text = "Введи логин и пароль. Код: EMPTY_CREDENTIALS.";
            return;
        }

        if (register && login.Length is < 4 or > 100)
        {
            _result.Text = "Введи логин длиной от 4 до 100 символов. Код: INVALID_LOGIN.";
            _login.Focus();
            return;
        }
        if (register && password.Length is < 8 or > 128)
        {
            _result.Text = "Введи пароль длиной от 8 до 128 символов. Код: INVALID_PASSWORD.";
            _password.Focus();
            return;
        }
        SetBusy(true);
        _result.Text = string.Empty;
        try
        {
            if (register)
            {
                await _api.RegisterAsync(login, password);
                _result.Text = "Аккаунт создан. Нажми «Войти».";
            }
            else
            {
                await _api.SignInAsync(login, password);
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (DiaryApiException error)
        {
            _result.Text = error.Message;
        }
        finally
        {
            if (!IsDisposed) SetBusy(false);
        }
    }
}
