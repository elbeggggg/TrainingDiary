namespace TrainingDiary.Client;

internal sealed class EntryDialog : Form
{
    public EntryDialog(string title, Func<Task> save, params (string Label, Control Input)[] fields)
    {
        Text = title;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(390, 98 + fields.Length * 41);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = DiaryUi.Background;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 2,
            Dock = DockStyle.Fill,
            Padding = new Padding(17)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (label, input) in fields)
        {
            input.Dock = DockStyle.Fill;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            layout.Controls.Add(DiaryUi.Label(label));
            layout.Controls.Add(input);
        }

        var saveButton = DiaryUi.Button("Сохранить", primary: true);
        var cancel = DiaryUi.Button("Отмена");
        cancel.DialogResult = DialogResult.Cancel;
        var actions = DiaryUi.Actions(saveButton, cancel);
        layout.Controls.Add(actions, 0, fields.Length);
        layout.SetColumnSpan(actions, 2);
        AcceptButton = saveButton;
        CancelButton = cancel;
        Controls.Add(layout);

        saveButton.Click += async (_, _) =>
        {
            saveButton.Enabled = cancel.Enabled = ControlBox = false;
            try
            {
                await save();
                DialogResult = DialogResult.OK;
            }
            catch (DiaryApiException error)
            {
                DiaryUi.ShowError(this, error.Message);
                if (error.SessionExpired)
                {
                    DialogResult = DialogResult.Retry;
                }
            }
            finally
            {
                saveButton.Enabled = cancel.Enabled = ControlBox = true;
            }
        };
    }
}
