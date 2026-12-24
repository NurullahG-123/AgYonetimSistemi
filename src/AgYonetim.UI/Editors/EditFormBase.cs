using System.ComponentModel;
using AgYonetim.Business;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;

namespace AgYonetim.UI.Editors;

/// <summary>
/// Tüm ekle/düzenle pencerelerinin ortak iskeleti: LayoutControl + Kaydet/İptal düğmeleri.
/// Alt sınıflar alanları oluşturur, nesneye yazar ve servise kaydeder (Template Method).
/// </summary>
[DesignerCategory("Code")]
public abstract class EditFormBase : XtraForm
{
    protected readonly LayoutControl FormLayout;
    private readonly SimpleButton _saveButton;

    protected EditFormBase(string title, int width = 520, int height = 420)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(width + 20, height + 30);

        FormLayout = new LayoutControl { Dock = DockStyle.Fill };
        FormLayout.Root.GroupBordersVisible = false;
        FormLayout.Root.Padding = new DevExpress.XtraLayout.Utils.Padding(14, 14, 12, 4);
        FormLayout.Root.DefaultLayoutType = DevExpress.XtraLayout.Utils.LayoutType.Vertical;
        FormLayout.OptionsItemText.TextToControlDistance = 10;

        var buttons = new PanelControl { Dock = DockStyle.Bottom, Height = 60, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _saveButton = new SimpleButton { Text = "Kaydet", Size = new Size(110, 34), Anchor = AnchorStyles.Right | AnchorStyles.Top };
        var cancel = new SimpleButton { Text = "İptal", Size = new Size(100, 34), Anchor = AnchorStyles.Right | AnchorStyles.Top, DialogResult = DialogResult.Cancel };
        _saveButton.Appearance.BackColor = Theme.Accent;
        _saveButton.Appearance.ForeColor = Color.White;
        _saveButton.ImageOptions.SvgImage = Theme.Svg("icon%20builder/actions_check");
        _saveButton.ImageOptions.AllowGlyphSkinning = DevExpress.Utils.DefaultBoolean.True;
        _saveButton.ImageOptions.SvgImageSize = new Size(16, 16);
        buttons.Controls.Add(_saveButton);
        buttons.Controls.Add(cancel);
        buttons.Resize += (_, _) =>
        {
            cancel.Location = new Point(buttons.Width - 124, 12);
            _saveButton.Location = new Point(buttons.Width - 242, 12);
        };
        _saveButton.Click += (_, _) => OnSave();

        Controls.Add(FormLayout);
        Controls.Add(buttons);
        AcceptButton = _saveButton;
        CancelButton = cancel;
    }

    protected LayoutControlItem AddField(string caption, Control editor, LayoutControlGroup? group = null) =>
        (group ?? FormLayout.Root).AddItem(caption, editor);

    protected LayoutControlItem AddMemo(string caption, MemoEdit memo, int height = 70, LayoutControlGroup? group = null)
    {
        var item = AddField(caption, memo, group);
        item.SizeConstraintsType = SizeConstraintsType.Custom;
        item.MinSize = new Size(100, height);
        item.MaxSize = new Size(0, height);
        return item;
    }

    protected void AddFiller() => FormLayout.Root.AddItem(new EmptySpaceItem());

    /// <summary>Ekrandaki değerleri nesneye aktarır ve ilgili servisle kaydeder.</summary>
    protected abstract void SaveEntity();

    private void OnSave()
    {
        try
        {
            SaveEntity();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is BusinessException or FormatException or ArgumentException)
        {
            // Doğrulama ve iş kuralı hataları: pencere açık kalır, kullanıcı düzeltir.
            Ui.ShowError(this, ex is BusinessException ? ex : new BusinessException(ex.Message, ex));
        }
    }

    protected static int? SelectedId(LookUpEdit lookup) => lookup.EditValue is int id ? id : null;
}
