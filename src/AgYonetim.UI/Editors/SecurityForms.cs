using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Editors;

public class UserEditForm : EditFormBase
{
    private readonly AuthService _auth;
    private readonly AppUser _entity;
    private readonly TextEdit _username = new();
    private readonly TextEdit _fullName = new();
    private readonly ImageComboBoxEdit _role = Ui.CreateEnumEditor<UserRole>();
    private readonly CheckEdit _active = new() { Text = "Hesap etkin" };
    private readonly TextEdit _password = new();
    private readonly TextEdit _confirm = new();

    public UserEditForm(AuthService auth, AppUser? entity)
        : base(entity == null ? "Yeni Kullanıcı" : $"Kullanıcıyı Düzenle - {entity.Username}", 520, 470)
    {
        _auth = auth;
        _entity = entity ?? new AppUser { Role = UserRole.Operator };

        _password.Properties.UseSystemPasswordChar = true;
        _confirm.Properties.UseSystemPasswordChar = true;
        _password.Properties.NullValuePrompt = entity == null ? "en az 8 karakter, harf + rakam" : "değiştirmek istemiyorsanız boş bırakın";
        _username.Properties.NullValuePrompt = "ör. mehmet.kaya";

        AddField("Kullanıcı adı *", _username);
        AddField("Ad soyad", _fullName);
        AddField("Rol *", _role);
        AddField(" ", _active).TextVisible = false;
        AddField(entity == null ? "Parola *" : "Yeni parola", _password);
        AddField("Parola (tekrar)", _confirm);
        var hint = new LabelControl
        {
            Text = "İzleyici: yalnızca panodaki özet durum.  Operatör: envanter, izleme, olaylar, AI.  Yönetici: tümü + kullanıcılar ve denetim kaydı.",
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        hint.Appearance.ForeColor = Theme.MutedText;
        hint.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        AddField(" ", hint).TextVisible = false;
        AddFiller();

        _username.Text = _entity.Username;
        _fullName.Text = _entity.FullName;
        _role.EditValue = _entity.Role;
        _active.Checked = _entity.IsActive;
    }

    protected override void SaveEntity()
    {
        if (_password.Text != _confirm.Text)
            throw new BusinessException("Parolalar birbiriyle aynı değil.");

        // Doğrulama başarısız olursa ekrandaki kayıt bozulmasın diye kopya üzerinde çalışılır.
        var user = new AppUser
        {
            Id = _entity.Id,
            CreatedAt = _entity.CreatedAt,
            Username = _username.Text,
            FullName = _fullName.Text,
            Role = (UserRole)_role.EditValue,
            IsActive = _active.Checked
        };
        _auth.SaveUser(user, string.IsNullOrEmpty(_password.Text) ? null : _password.Text);
    }
}

public class ChangePasswordForm : EditFormBase
{
    private readonly AuthService _auth;
    private readonly TextEdit _current = new();
    private readonly TextEdit _new = new();
    private readonly TextEdit _confirm = new();

    public ChangePasswordForm(AuthService auth) : base("Parolamı Değiştir", 460, 300)
    {
        _auth = auth;
        foreach (var edit in new[] { _current, _new, _confirm })
            edit.Properties.UseSystemPasswordChar = true;
        _new.Properties.NullValuePrompt = "en az 8 karakter, harf + rakam";

        AddField("Mevcut parola *", _current);
        AddField("Yeni parola *", _new);
        AddField("Yeni parola (tekrar) *", _confirm);
        AddFiller();
    }

    protected override void SaveEntity()
    {
        if (_new.Text != _confirm.Text)
            throw new BusinessException("Yeni parolalar birbiriyle aynı değil.");
        _auth.ChangeOwnPassword(_current.Text, _new.Text);
    }
}
