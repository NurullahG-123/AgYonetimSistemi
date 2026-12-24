using System.Drawing.Drawing2D;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;

namespace AgYonetim.UI.Modules;

/// <summary>
/// GridControl tabanlı liste ekranlarının generic temeli. Listeleme, seçim, çift tıkla düzenleme,
/// silme onayı, komut düğmeleri ve dışa aktarma burada; alt sınıflar yalnızca sütunları ve CRUD çağrılarını belirtir.
/// </summary>
public abstract class GridModuleBase<T> : ModuleBase where T : BaseEntity
{
    protected readonly GridControl Grid;
    protected readonly GridView View;

    /// <summary>Listeyi saran kart; alt sınıflar onu bölünmüş bir düzene taşıyabilir.</summary>
    protected readonly CardPanel GridCard = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };

    private readonly Dictionary<GridColumn, Func<object?, Color>> _badgeColumns = new();
    private readonly SimpleButton? _editButton, _deleteButton;
    private readonly bool _canEdit;

    protected GridModuleBase(AppServices services) : base(services)
    {
        Grid = new GridControl { Dock = DockStyle.Fill };
        View = new GridView(Grid);
        Grid.MainView = View;
        ConfigureView();

        var search = new SearchControl { Client = Grid, Location = new Point(12, 10), Width = 340 };
        search.Properties.NullValuePrompt = "Listede ara...";
        var searchBar = new Panel { Dock = DockStyle.Top, Height = 54 };
        searchBar.Controls.Add(search);
        GridCard.Controls.Add(Grid);
        GridCard.Controls.Add(searchBar);
        GridCard.PaintSurface(searchBar);
        Body.Controls.Add(GridCard);

        // Komutlar yalnızca yetkisi olan kullanıcıya gösterilir.
        _canEdit = EditPermission is { } edit && Session.Can(edit);
        AddCommand("Yenile", "icon%20builder/actions_refresh", RefreshData, tooltip: "Listeyi yenile (F5)");
        if (Session.Can(Permission.ExportData))
        {
            AddMenuCommand("Dışa aktar", "export/export",
                ("Excel (.xlsx)", "export/exporttoxlsx", () => Export("Excel dosyası|*.xlsx", "xlsx", p => Grid.ExportToXlsx(p))),
                ("PDF", "export/exporttopdf", () => Export("PDF dosyası|*.pdf", "pdf", p => { using var link = CreatePrintLink(); link.ExportToPdf(p); })),
                ("Yazdır / önizle", "print/preview", () => Ui.Run(FindForm(), () => CreatePrintLink().ShowRibbonPreview(LookAndFeel))));
        }
        if (_canEdit)
        {
            _deleteButton = AddCommand("Sil", "icon%20builder/actions_trash", DeleteSelected, tooltip: "Seçili kaydı sil (Delete)");
            _editButton = AddCommand("Düzenle", "icon%20builder/actions_edit", EditSelected, tooltip: "Seçili kaydı düzenle (Enter)");
            AddCommand("Yeni", "icon%20builder/actions_add", AddNew, primary: true, tooltip: "Yeni kayıt (Ctrl+N)");
        }

        ConfigureColumns();
        View.FocusedRowChanged += (_, _) => SelectionChanged();
    }

    private void ConfigureView()
    {
        View.OptionsBehavior.Editable = false;
        View.OptionsView.ShowGroupPanel = false;
        View.OptionsView.ShowIndicator = false;
        View.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        View.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        View.OptionsView.EnableAppearanceEvenRow = false;
        View.OptionsView.ColumnAutoWidth = true;
        View.OptionsView.BestFitMode = GridBestFitMode.Fast;
        View.OptionsSelection.EnableAppearanceFocusedCell = false;
        View.OptionsSelection.EnableAppearanceHideSelection = false;
        View.FocusRectStyle = DrawFocusRectStyle.None;
        View.OptionsFind.AllowFindPanel = false; // Yerine kartla aynı zeminde duran SearchControl kullanılır.
        View.OptionsMenu.ShowGroupSortSummaryItems = true;
        View.RowHeight = 42;
        View.ColumnPanelRowHeight = 38;
        View.Appearance.Row.Font = Theme.Font(9.75f);
        View.Appearance.HeaderPanel.Font = Theme.Font(9f, semibold: true);
        View.Appearance.HeaderPanel.Options.UseFont = true;
        View.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        View.CustomDrawColumnHeader += Ui.DrawFlatHeader;
        View.CustomDrawCell += DrawBadgeCell;
        View.CustomDrawEmptyForeground += (_, e) =>
        {
            var text = string.IsNullOrEmpty(View.FindFilterText) ? "Henüz kayıt yok. 'Yeni' ile ekleyebilirsiniz." : "Aramayla eşleşen kayıt yok.";
            e.Cache.DrawString(text, Theme.Font(10.5f), e.Cache.GetSolidBrush(Theme.MutedText), e.Bounds,
                new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            e.Handled = true;
        };
        View.DoubleClick += (_, _) =>
        {
            var hit = View.CalcHitInfo(Grid.PointToClient(MousePosition));
            if (hit.InRow) EditSelected();
        };
        Grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) DeleteSelected();
            else if (e.KeyCode == Keys.Enter) EditSelected();
        };
    }

    public T? Selected => View.GetFocusedRow() as T;

    /// <summary>Ekle/düzenle/sil için gereken yetki; null ise liste salt okunurdur.</summary>
    protected virtual Permission? EditPermission => Permission.EditInventory;

    protected bool CanEdit => _canEdit;

    protected abstract void ConfigureColumns();
    protected abstract List<T> LoadItems();
    protected abstract bool ShowEditor(T? item);
    protected abstract void DeleteItem(T item);
    protected abstract string DescribeItem(T item);

    /// <summary>Başlık altındaki özet metni, ör. "12 cihaz · 9 çevrimiçi".</summary>
    protected virtual string DescribeList(List<T> items) => $"{items.Count} kayıt";

    protected virtual void OnSelectionChanged(T? item) { }

    private void SelectionChanged()
    {
        var item = Selected;
        if (_editButton != null) _editButton.Enabled = item != null;
        if (_deleteButton != null) _deleteButton.Enabled = item != null;
        OnSelectionChanged(item);
    }

    // ---------------------------------------------------------------- Sütunlar

    protected GridColumn AddColumn(string field, string caption, int width = 120, string? format = null)
    {
        var column = View.Columns.AddVisible(field, caption);
        column.Width = width;
        if (format != null)
        {
            column.DisplayFormat.FormatType = FormatType.Custom;
            column.DisplayFormat.FormatString = format;
        }
        return column;
    }

    protected GridColumn AddEnumColumn<TEnum>(string field, string caption, int width = 110) where TEnum : struct, Enum
    {
        var column = AddColumn(field, caption, width);
        var repo = Ui.CreateEnumRepository<TEnum>();
        Grid.RepositoryItems.Add(repo);
        column.ColumnEdit = repo;
        return column;
    }

    /// <summary>Değeri renkli bir rozet (ör. "● Çevrimiçi") olarak çizilen enum sütunu.</summary>
    protected GridColumn AddBadgeColumn<TEnum>(string field, string caption, Func<TEnum, Color> color, int width = 120)
        where TEnum : struct, Enum
    {
        var column = AddEnumColumn<TEnum>(field, caption, width);
        _badgeColumns[column] = value => value is TEnum e ? color(e) : Theme.Slate;
        return column;
    }

    private void DrawBadgeCell(object sender, RowCellCustomDrawEventArgs e)
    {
        if (!_badgeColumns.TryGetValue(e.Column, out var colorOf) || e.CellValue == null) return;

        // Enum sütunlarında görünen metin editörden gelir; e.DisplayText boş olabilir.
        var text = View.GetRowCellDisplayText(e.RowHandle, e.Column);
        if (string.IsNullOrEmpty(text)) text = e.CellValue.ToString() ?? string.Empty;
        e.DisplayText = string.Empty;
        e.DefaultDraw(); // Satırın seçili/üzerine gelinmiş zeminini çizer.

        var color = colorOf(e.CellValue);
        var font = Theme.Font(9f, semibold: true);
        var textSize = TextRenderer.MeasureText(text, font);
        const int height = 24, dot = 7;
        var pill = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - height) / 2,
            Math.Min(e.Bounds.Width - 8, textSize.Width + dot + 22), height);

        var g = e.Cache.Graphics;
        var oldMode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.RoundRect(pill, height / 2f))
        using (var back = new SolidBrush(Theme.Tint(color)))
            g.FillPath(back, path);
        using (var dotBrush = new SolidBrush(color))
            g.FillEllipse(dotBrush, pill.X + 10, pill.Y + (height - dot) / 2f, dot, dot);
        g.SmoothingMode = oldMode;

        var textRect = new Rectangle(pill.X + 10 + dot + 6, pill.Y, pill.Width - dot - 18, height);
        TextRenderer.DrawText(g, text, font, textRect, Theme.IsDark ? Theme.Blend(color, Color.White, 0.35) : Theme.Blend(color, Color.Black, 0.2),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        e.Handled = true;
    }

    // ---------------------------------------------------------------- Komutlar

    public override void RefreshData()
    {
        var focusedId = Selected?.Id;
        List<T> items = [];
        if (!Ui.Run(FindForm(), () => items = LoadItems()))
            return;

        Grid.DataSource = items;
        Subtitle = DescribeList(items);
        if (focusedId != null)
        {
            var handle = View.LocateByValue(nameof(BaseEntity.Id), focusedId.Value);
            if (handle >= 0) View.FocusedRowHandle = handle;
        }
        SelectionChanged();
    }

    public override void AddNew()
    {
        if (!_canEdit) return;
        if (ShowEditor(null)) RefreshData();
    }

    public void EditSelected()
    {
        if (!_canEdit) return;
        if (Selected is not { } item)
        {
            Ui.Info(FindForm(), "Lütfen listeden bir kayıt seçin.");
            return;
        }
        ShowEditor(item);
        RefreshData(); // İptal edilse bile ekrandaki nesneyi veritabanındaki hâline döndür.
    }

    public void DeleteSelected()
    {
        if (!_canEdit) return;
        if (Selected is not { } item)
        {
            Ui.Info(FindForm(), "Lütfen silinecek kaydı seçin.");
            return;
        }
        if (!Ui.Confirm(FindForm(), $"{DescribeItem(item)} silinsin mi?\nBu işlem geri alınamaz."))
            return;
        if (Ui.Run(FindForm(), () => DeleteItem(item)))
            RefreshData();
    }

    /// <summary>
    /// PDF ve yazdırma için yatay A4 sayfa düzeni: üstte rapor başlığı, tarih ve kullanıcı, altta sayfa numarası.
    /// </summary>
    private PrintableComponentLink CreatePrintLink()
    {
        var link = new PrintableComponentLink(new PrintingSystem())
        {
            Component = Grid,
            Landscape = true,
            PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4,
            Margins = new System.Drawing.Printing.Margins(40, 40, 80, 50)
        };
        var header = new PageHeaderArea(new[] { $"Ağ Yönetim Sistemi — {Title}", "", $"{DateTime.Now:dd.MM.yyyy HH:mm} · {Session.User?.DisplayName}" },
            new DevExpress.Drawing.DXFont("Segoe UI", 11f, DevExpress.Drawing.DXFontStyle.Bold), BrickAlignment.Near);
        var footer = new PageFooterArea(new[] { "", "", "Sayfa [Page #] / [Pages #]" },
            new DevExpress.Drawing.DXFont("Segoe UI", 9f), BrickAlignment.Near);
        link.PageHeaderFooter = new PageHeaderFooter(header, footer);
        link.CreateDocument();
        return link;
    }

    private void Export(string filter, string extension, Action<string> export)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = filter,
            FileName = $"{Title.Split(' ')[0]}_{DateTime.Now:yyyyMMdd_HHmm}.{extension}"
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        if (Ui.Run(FindForm(), () => export(dialog.FileName)) &&
            Ui.Confirm(FindForm(), "Dosya kaydedildi. Şimdi açmak ister misiniz?"))
        {
            Ui.Run(FindForm(), () => System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true }));
        }
    }
}
