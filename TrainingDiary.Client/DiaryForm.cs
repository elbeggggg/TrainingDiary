using System.Globalization;

namespace TrainingDiary.Client;

internal sealed class DiaryForm : Form
{
    private readonly DiaryApi _api;
    private readonly TabControl _pages = new() { Dock = DockStyle.Fill };
    private readonly TabPage _diaryPage = new("Тренировки");
    private readonly TabPage _statsPage = new("Статистика");
    private readonly DataGridView _trainings = CreateGrid();
    private readonly DataGridView _exercises = CreateGrid();
    private readonly Button _addTraining = DiaryUi.Button("Добавить", primary: true);
    private readonly Button _editTraining = DiaryUi.Button("Изменить");
    private readonly Button _deleteTraining = DiaryUi.Button("Удалить");
    private readonly Button _addExercise = DiaryUi.Button("Добавить", primary: true);
    private readonly Button _editExercise = DiaryUi.Button("Изменить");
    private readonly Button _deleteExercise = DiaryUi.Button("Удалить");
    private readonly Button _refresh = DiaryUi.Button("Обновить");
    private readonly Button _logOut = DiaryUi.Button("Выйти");
    private readonly ComboBox _exercisePicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly Label _trainingCount = DiaryUi.Label(string.Empty, heading: true);
    private readonly Label _totalVolume = DiaryUi.Label(string.Empty, heading: true);
    private readonly ProgressChart _chart = new() { Dock = DockStyle.Fill };

    private bool _busy;

    public DiaryForm(DiaryApi api, string login)
    {
        _api = api;
        Text = "Дневник тренировок";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1020, 630);
        MinimumSize = new Size(870, 535);
        BackColor = DiaryUi.Background;

        AddColumn(_trainings, "Дата", nameof(TrainingRow.Date), 100, "dd.MM.yyyy");
        AddColumn(_exercises, "Упражнение", nameof(ExerciseRow.Name), 50);
        AddColumn(_exercises, "Подходы", nameof(ExerciseRow.Sets), 16);
        AddColumn(_exercises, "Повторы", nameof(ExerciseRow.Repetitions), 16);
        AddColumn(_exercises, "Вес, кг", nameof(ExerciseRow.WeightKg), 18, "0.##");

        _diaryPage.Controls.Add(BuildDiaryPage());
        _statsPage.Controls.Add(BuildStatsPage());
        _pages.TabPages.AddRange([_diaryPage, _statsPage]);

        var root = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(16) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(DiaryUi.Label($"Дневник тренировок  ·  {login}", heading: true), 0, 0);
        header.Controls.Add(_refresh, 1, 0);
        header.Controls.Add(_logOut, 2, 0);
        _refresh.Anchor = _logOut.Anchor = AnchorStyles.Right;
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(_pages, 0, 1);
        Controls.Add(root);

        Shown += async (_, _) => await RunAsync(() => LoadTrainingsAsync());
        _pages.Selecting += (_, args) => args.Cancel = _busy;
        _pages.SelectedIndexChanged += async (_, _) => await RunAsync(RefreshPageAsync);
        _refresh.Click += async (_, _) => await RunAsync(RefreshPageAsync);
        _trainings.SelectionChanged += async (_, _) => await RunAsync(LoadExercisesAsync);
        _exercisePicker.SelectedIndexChanged += async (_, _) => await RunAsync(LoadProgressAsync);
        _exercises.SelectionChanged += (_, _) => UpdateActions();
        _addTraining.Click += async (_, _) => await RunAsync(() => EditTrainingAsync(null));
        _editTraining.Click += async (_, _) => await RunAsync(() => EditTrainingAsync(SelectedTraining));
        _deleteTraining.Click += async (_, _) => await RunAsync(DeleteTrainingAsync);
        _addExercise.Click += async (_, _) => await RunAsync(() => EditExerciseAsync(null));
        _editExercise.Click += async (_, _) => await RunAsync(() => EditExerciseAsync(SelectedExercise));
        _deleteExercise.Click += async (_, _) => await RunAsync(DeleteExerciseAsync);
        _logOut.Click += async (_, _) => await RunAsync(async () =>
        {
            await _api.LogoutAsync();
            EndSession();
        });
        UpdateActions();
    }

    private TrainingRow? SelectedTraining => _trainings.CurrentRow?.DataBoundItem as TrainingRow;
    private ExerciseRow? SelectedExercise => _exercises.CurrentRow?.DataBoundItem as ExerciseRow;

    private Control BuildDiaryPage()
    {
        var layout = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(GridSection("Даты тренировок", _trainings, _addTraining, _editTraining, _deleteTraining), 0, 0);
        layout.Controls.Add(GridSection("Упражнения", _exercises, _addExercise, _editExercise, _deleteExercise), 1, 0);
        return layout;
    }

    private Control BuildStatsPage()
    {
        var layout = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(15) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var summary = DiaryUi.Actions(_trainingCount, _totalVolume);
        _trainingCount.Margin = new Padding(3, 10, 30, 3);
        _totalVolume.Margin = new Padding(3, 10, 3, 3);
        layout.Controls.Add(summary, 0, 0);
        layout.Controls.Add(DiaryUi.Actions(DiaryUi.Label("Упражнение для графика"), _exercisePicker), 0, 1);
        layout.Controls.Add(_chart, 0, 2);
        return layout;
    }

    private static Control GridSection(string title, DataGridView grid, params Button[] buttons)
    {
        var layout = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(DiaryUi.Label(title, heading: true), 0, 0);
        layout.Controls.Add(DiaryUi.Actions(buttons), 0, 1);
        layout.Controls.Add(grid, 0, 2);
        return layout;
    }

    private static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = DiaryUi.Line
        };
        grid.DefaultCellStyle.ForeColor = DiaryUi.Ink;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(217, 241, 238);
        grid.DefaultCellStyle.SelectionForeColor = DiaryUi.Ink;
        grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        grid.RowTemplate.Height = 29;
        return grid;
    }

    private static void AddColumn(DataGridView grid, string header, string property, float width, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = property,
            FillWeight = width,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        if (format is not null)
        {
            column.DefaultCellStyle.Format = format;
            column.DefaultCellStyle.FormatProvider = DiaryUi.Russian;
        }

        grid.Columns.Add(column);
    }

    private Task RefreshPageAsync() =>
        _pages.SelectedTab == _statsPage ? LoadStatsAsync() : LoadTrainingsAsync(SelectedTraining?.Id);

    private async Task LoadTrainingsAsync(int? selectedId = null)
    {
        _trainings.DataSource = await _api.GetTrainingsAsync();
        if (selectedId is not null)
        {
            foreach (DataGridViewRow row in _trainings.Rows)
            {
                if (row.DataBoundItem is TrainingRow training && training.Id == selectedId)
                {
                    _trainings.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }
        await LoadExercisesAsync();
    }

    private async Task LoadExercisesAsync()
    {
        _exercises.DataSource = null;
        if (SelectedTraining is { } training)
        {
            _exercises.DataSource = await _api.GetExercisesAsync(training.Id);
        }
    }

    private async Task EditTrainingAsync(TrainingRow? training)
    {
        var date = new TextBox
        {
            MaxLength = 10,
            Text = (training?.Date ?? DateOnly.FromDateTime(DateTime.Today)).ToString("dd.MM.yyyy", DiaryUi.Russian)
        };

        var selectedId = training?.Id;
        using var dialog = new EntryDialog(training is null ? "Добавить тренировку" : "Изменить тренировку", async () =>
        {
            if (!DateOnly.TryParseExact(date.Text.Trim(), "dd.MM.yyyy", DiaryUi.Russian, DateTimeStyles.None, out var value))
            {
                throw new DiaryApiException("Укажи дату в формате ДД.ММ.ГГГГ. Код: INVALID_DATE.");
            }

            if (training is null)
            {
                selectedId = (await _api.CreateTrainingAsync(value)).Id;
            }
            else
            {
                await _api.UpdateTrainingAsync(training.Id, value);
            }
        }, ("Дата (ДД.ММ.ГГГГ)", date));
        var result = dialog.ShowDialog(this);
        if (result == DialogResult.OK)
        {
            await LoadTrainingsAsync(selectedId);
        }
        else if (result == DialogResult.Retry)
        {
            EndSession();
        }
    }

    private async Task DeleteTrainingAsync()
    {
        if (SelectedTraining is not { } training || MessageBox.Show(this,
            $"Удалить тренировку за {training.Date:dd.MM.yyyy} и все её упражнения?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        await _api.DeleteTrainingAsync(training.Id);
        await LoadTrainingsAsync();
    }

    private async Task EditExerciseAsync(ExerciseRow? exercise)
    {
        if (SelectedTraining is not { } training)
        {
            return;
        }

        var name = new TextBox { Text = exercise?.Name ?? string.Empty, MaxLength = 150 };
        var sets = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = exercise?.Sets ?? 3 };
        var repeats = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = exercise?.Repetitions ?? 8 };
        var weight = new NumericUpDown
        {
            Minimum = 0.01m, Maximum = 9_999_999.99m, DecimalPlaces = 2, Increment = 0.5m,
            Value = exercise?.WeightKg ?? 1m
        };
        using var dialog = new EntryDialog(exercise is null ? "Добавить упражнение" : "Изменить упражнение", async () =>
        {
            var input = new ExerciseInput(name.Text.Trim(), (int)sets.Value, (int)repeats.Value, weight.Value);
            if (input.Name.Length == 0)
            {
                throw new DiaryApiException("Введи название упражнения. Код: INVALID_EXERCISE_NAME.");
            }

            if (exercise is null)
            {
                await _api.CreateExerciseAsync(training.Id, input);
            }
            else
            {
                await _api.UpdateExerciseAsync(exercise.Id, input);
            }
        }, ("Название", name), ("Подходы", sets), ("Повторения", repeats), ("Вес, кг", weight));
        var result = dialog.ShowDialog(this);
        if (result == DialogResult.OK)
        {
            await LoadExercisesAsync();
        }
        else if (result == DialogResult.Retry)
        {
            EndSession();
        }
    }

    private async Task DeleteExerciseAsync()
    {
        if (SelectedExercise is not { } exercise || MessageBox.Show(this,
            $"Удалить упражнение «{exercise.Name}»?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        await _api.DeleteExerciseAsync(exercise.Id);
        await LoadExercisesAsync();
    }

    private async Task LoadStatsAsync()
    {
        var summary = await _api.GetSummaryAsync();
        _trainingCount.Text = $"Всего тренировок: {summary.TrainingCount}";
        _totalVolume.Text = $"Общий тоннаж: {summary.TotalVolumeKg.ToString("#,0.##", DiaryUi.Russian)} кг";
        var previous = _exercisePicker.SelectedItem as string;
        _exercisePicker.DataSource = summary.ExerciseNames;
        if (previous is not null && summary.ExerciseNames.Contains(previous))
        {
            _exercisePicker.SelectedItem = previous;
        }

        await LoadProgressAsync();
    }

    private async Task LoadProgressAsync()
    {
        _chart.SetPoints([]);
        if (_exercisePicker.SelectedItem is string name)
        {
            _chart.SetPoints(await _api.GetProgressAsync(name));
        }
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed)
        {
            return;
        }

        _busy = true;
        UpdateActions();
        try
        {
            await action();
        }
        catch (DiaryApiException error)
        {
            DiaryUi.ShowError(this, error.Message);
            if (error.SessionExpired)
            {
                EndSession();
            }
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                UpdateActions();
            }
        }
    }

    private void UpdateActions()
    {
        var hasTraining = SelectedTraining is not null;
        var hasExercise = SelectedExercise is not null;
        _trainings.Enabled = _exercises.Enabled = _exercisePicker.Enabled = !_busy;
        _addTraining.Enabled = _refresh.Enabled = _logOut.Enabled = !_busy;
        _editTraining.Enabled = _deleteTraining.Enabled = _addExercise.Enabled = !_busy && hasTraining;
        _editExercise.Enabled = _deleteExercise.Enabled = !_busy && hasExercise;
    }

    private void EndSession()
    {
        _api.ClearSession();
        DialogResult = DialogResult.Retry;
    }
}
