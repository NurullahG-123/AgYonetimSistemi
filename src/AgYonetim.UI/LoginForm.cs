using System.ComponentModel;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.UI.Helpers;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;

namespace AgYonetim.UI;

/// <summary>
/// Oturum açma penceresi. Sistemde hiç kullanıcı yoksa ilk yönetici hesabını oluşturma formuna dönüşür
/// (varsayılan/tahmin edilebilir bir yönetici parolası hiçbir zaman bulunmaz).
/// </summary>
[DesignerCategory("Code")]
public class LoginForm : XtraForm
{
    private const int FieldWidth = 340;
    private const int SideMargin = 50;

    private readonly AppServices _services;
    private readonly bool _setupMode;
    private readonly TextEdit _username = new();
    private readonly ButtonEdit _password = new();
    private readonly TextEdit _fullName = new();
    private readonly ButtonEdit _confirm = new();
    private readonly LabelControl _message = new();
    private readonly LabelControl _capsLock = new();
    private readonly SimpleButton _submit = new();
    private int _y;

    public LoginForm(AppServices services, string? notice = null)
    {
        _services = services;
        _setupMode = !services.Auth.HasAnyUser();

        Text = "Ağ Yönetim Sistemi";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        IconOptions.Icon = Theme.AppIcon;

        BuildLayout();
        if (!string.IsNullOrEmpty(notice))
            ShowMessage(notice, isError: false);

        KeyDown += (_, _) => UpdateCapsLock();
        Shown += (_, _) =>
        {
            Activate();
            (_setupMode ? _fullName : _username).Focus();
            UpdateCapsLock();
        };
    }

    private void BuildLayout()
    {
        _y = 34;

        var icon = new PictureEdit
        {
            Location = new Point(SideMargin, _y),
            Size = new Size(52, 52),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        icon.Properties.ShowMenu = false;
        icon.Properties.ReadOnly = true;
        icon.Properties.AllowFocused = false;
        icon.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        icon.Image = Theme.RenderSvg(Theme.Svg("icon%20builder/security_lock"), Theme.Accent, 36);
        icon.BackColor = Color.Transparent;
        icon.Properties.Appearance.BackColor = Color.Transparent;
        Controls.Add(icon);
        _y += 64;

        AddLabel(_setupMode ? "İlk kurulum" : "Ağ Yönetim Sistemi", Theme.Font(17f, semibold: true), 34);
        AddLabel(_setupMode
                ? "Uygulamayı kullanmaya başlamak için yönetici hesabını oluşturun. Diğer kullanıcıları daha sonra 'Kullanıcılar' ekranından ekleyebilirsiniz."
                : "Devam etmek için oturum açın.",
            Theme.Font(9.75f), _setupMode ? 60 : 26, muted: true);
        _y += 14;

        if (_setupMode)
            AddField("Ad soyad", _fullName, "ör. Ayşe Yılmaz");
        AddField("Kullanıcı adı", _username, _setupMode ? "ör. ayse.yilmaz" : "");
        AddField("Parola", _password, "", password: true);
        if (_setupMode)
        {
            AddField("Parola (tekrar)", _confirm, "", password: true);
            AddLabel("En az 8 karakter; harf ve rakam içermeli.", Theme.Font(8.75f), 20, muted: true);
        }

        _capsLock.Text = "⚠ Caps Lock açık";
        _capsLock.Appearance.ForeColor = Theme.Warning;
        _capsLock.Location = new Point(SideMargin, _y);
        _capsLock.Visible = false;
        Controls.Add(_capsLock);
        _y += 22;

        _message.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _message.Width = FieldWidth;
        _message.Location = new Point(SideMargin, _y);
        _message.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _message.Visible = false;
        Controls.Add(_message);
        _y += 40;

        _submit.Text = _setupMode ? "Hesabı oluştur ve giriş yap" : "Giriş yap";
        _submit.Size = new Size(FieldWidth, 40);
        _submit.Location = new Point(SideMargin, _y);
        _submit.Appearance.BackColor = DXSkinColors.FillColors.Primary;
        _submit.Appearance.Font = Theme.Font(10.5f, semibold: true);
        _submit.Click += (_, _) => Submit();
        Controls.Add(_submit);
        AcceptButton = _submit;
        _y += 40 + 36;

        ClientSize = new Size(FieldWidth + 2 * SideMargin, _y);
    }

    private void AddLabel(string text, Font font, int height, bool muted = false)
    {
        var label = new LabelControl
        {
            Text = text,
            AutoSizeMode = LabelAutoSizeMode.None,
            Location = new Point(SideMargin, _y),
            Size = new Size(FieldWidth, height)
        };
        label.Appearance.Font = font;
        label.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        if (muted) label.Appearance.ForeColor = Theme.MutedText;
        Controls.Add(label);
        _y += height;
    }

    private void AddField(string caption, TextEdit editor, string prompt, bool password = false)
    {
        var label = new LabelControl { Text = caption, Location = new Point(SideMargin, _y) };
        label.Appearance.Font = Theme.Font(9f, semibold: true);
        Controls.Add(label);
        _y += 22;

        editor.Location = new Point(SideMargin, _y);
        editor.Size = new Size(FieldWidth, 34);
        editor.Properties.AutoHeight = false;
        editor.Properties.Appearance.Font = Theme.Font(10.5f);
        editor.Properties.NullValuePrompt = prompt;
        editor.Properties.MaxLength = password ? 128 : 100;
        if (password && editor is ButtonEdit buttonEdit)
        {
            // Parola gizli yazılır; göz düğmesiyle geçici olarak gösterilebilir.
            buttonEdit.Properties.UseSystemPasswordChar = true;
            buttonEdit.Properties.Buttons.Clear();
            var reveal = new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Glyph)
            {
                ToolTip = "Parolayı göster/gizle"
            };
            reveal.ImageOptions.SvgImage = Theme.Svg("icon%20builder/security_visibility");
            reveal.ImageOptions.SvgImageSize = new Size(16, 16);
            buttonEdit.Properties.Buttons.Add(reveal);
            buttonEdit.ButtonClick += (_, _) =>
                buttonEdit.Properties.UseSystemPasswordChar = !buttonEdit.Properties.UseSystemPasswordChar;
        }
        editor.KeyUp += (_, _) => UpdateCapsLock();
        Controls.Add(editor);
        _y += 34 + 14;
    }

    private void UpdateCapsLock() => _capsLock.Visible = Control.IsKeyLocked(Keys.CapsLock);

    private void ShowMessage(string text, bool isError = true)
    {
        _message.Text = text;
        _message.Appearance.ForeColor = isError ? Theme.Danger : Theme.Accent;
        _message.Visible = true;
    }

    private void Submit()
    {
        _submit.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            if (_setupMode)
            {
                if (_password.Text != _confirm.Text)
                    throw new BusinessException("Parolalar birbiriyle aynı değil.");
                _services.Auth.CreateInitialAdmin(_username.Text, _fullName.Text, _password.Text);
            }
            else
            {
                _services.Auth.Login(_username.Text, _password.Text);
            }
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (BusinessException ex)
        {
            ShowMessage(ex.Message);
            _password.Text = string.Empty;
            _confirm.Text = string.Empty;
            _password.Focus();
        }
        catch (Exception ex)
        {
            Ui.ShowError(this, ex);
        }
        finally
        {
            _submit.Enabled = true;
            Cursor = Cursors.Default;
        }
    }
}
