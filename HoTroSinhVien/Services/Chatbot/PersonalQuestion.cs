using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HoTroSinhVien.Services.Chatbot;

public enum PersonalTopic { Profile, Gpa, Schedule, Remaining, Failed, Denied }
public sealed record StudentQuery(PersonalTopic Topic, string Text);

public static class PersonalQuestion
{
    public static StudentQuery? Parse(string message)
    {
        // Preserve the distinction between the pronoun “tôi” and the evening “tối”.
        var decomposed = message.Normalize().ToLowerInvariant().Replace("tối","buoitoi").Replace("tôi","daitu").Replace('đ','d').Normalize(NormalizationForm.FormD);
        var plain = new string(decomposed.Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var normalized = Regex.Replace(plain, @"[^a-z0-9/.-]+", " ").Trim(' ','.');
        var text = normalized.Replace("daitu","toi");
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.CultureInvariant);
        StudentQuery Ask(PersonalTopic topic) => new(topic, topic==PersonalTopic.Schedule ? normalized : text);

        if (Has(@"\b(gpa|lich hoc|tkb|thong tin|mon truot|mon no|bang diem|diem trung binh|thoi khoa bieu|mon chua hoc|ho so)\b") &&
            Has(@"\b(cua ban (?!than\b)[a-z]+|cua (sinh vien|sv|nguoi khac)|[a-z]{2,6}\d{5,10})\b"))
            return Ask(PersonalTopic.Denied);

        // Public policy, how-to and advisory questions still belong to the FAQ channel.
        if (Has(@"\b(quy che|quy dinh|dieu kien|thu tuc|hoc bong|co duoc khong|phuc khao|canh bao|hoc phi|le phi|tot nghiep|cach tinh|cong thuc|huong dan|dang ky|dang nhap|thay doi|cap nhat|chinh sua|mat khau|o dau de|xem o dau|xem tai dau|xem the nao|lam the nao|phai lam gi|co sao khong|bi gi|xu ly|doi lich|cach doi|cach lay|cach tra|dong bo|cai thien|ke hoach|muc tieu|du kien|the manh|nang luc)\b") ||
            Has(@"\b(cach xem|xem (lich hoc|tkb|gpa) (o dau|tai dau|nhu the nao)|neu|tim o dau)\b"))
            return null;

        bool self = Has(@"\b(toi|minh|em|tui|to|cua ban than)\b");
        if (Has(@"\b(toi|minh|em|tui|to) la ai\b") ||
            self && Has(@"\b(thong tin (ca nhan|tai khoan|cua)|tai khoan (cua|toi|minh|em)|ten toi|ten minh|ho so|ho ten|ten (gi|la|cua)|ma (sinh vien|sv)|msv|mssv|lop (nao|gi|hanh chinh|cua)|khoa (nao|may|cua)|nganh (nao|gi|cua)|chuyen nganh|nam nhap hoc|nhap hoc nam|email (cua|toi|minh|em))\b") ||
            Has(@"^(thong tin tai khoan|ho so ca nhan|thong tin ca nhan)$"))
            return Ask(PersonalTopic.Profile);

        if (Has(@"\b(gpa|diem trung binh tich luy|dtbtl)\b") &&
            !Has(@"\b(la gi|ky|nam|can|dat|tang|giam|bao nhieu thi|duoc gi|toi thieu|toi da|bao nhieu la|bao nhieu de)\b|\d") &&
            (self || Has(@"\bhien tai\b|^gpa( bao nhieu)?$")))
            return Ask(PersonalTopic.Gpa);

        if (!Has(@"\b(truot|rot|no|chua dat|hoc lai|hoc ky|hom nay|mai|tuan nay|tuan sau|ky nay|ky sau|diem)\b") && Has(@"\b(chua hoc|chua tung hoc|con (lai )?(nhung |cac )?mon (bat buoc|nao|gi)|con bao nhieu (hoc phan|mon)|mon (bat buoc )?con lai)\b") &&
            !Has(@"\b(la gi|thi sao|co duoc|tien quyet|bi sao)\b"))
            return Ask(PersonalTopic.Remaining);

        if (Has(@"\b(truot mon|mon truot|mon nao (bi )?truot|truot bao nhieu|truot may mon|truot nhung mon|truot cac mon|rot mon|mon rot|no mon|mon no|no bao nhieu|no nhung mon|no may mon|con no (mon|tin chi|nhung|bao nhieu)|chua dat|phai hoc lai|mon (bi )?f)\b") &&
            !Has(@"\b(la gi|thi sao|bao nhieu lan|co phai|co duoc|co bi truot thi|thi lai|the nao|bi sao)\b") &&
            (self || Has(@"\b(mon nao|mon gi|bao nhieu|danh sach|liet ke)\b|^(mon truot|mon no|no mon|mon rot)$")))
            return Ask(PersonalTopic.Failed);

        if (Has(@"\b(lich thi|lich ca nhan|lich hoc la|tra cuu lich hoc o|lich hoc chung|xem nhu the nao|xem lich hoc tren|xem tkb tren|lich hoc phi|la gi|lich hoc o dau|tra cuu o dau|lich nghi|hoc lai|hoc bong)\b"))
            return null;
        if (Has(@"\b(lich hoc|thoi khoa bieu|tkb)\b") ||
            ChatDateParser.HasTime(text) && Has(@"\b(hoc gi|hoc mon|hoc nhung mon|phai hoc|hoc o dau|hoc may gio|mon gi|mon nao|hoc phong|phong nao|di hoc|co hoc|may tiet|hoc tiet|hoc luc|hoc may|co lich|lich|hoc khong)\b"))
            return Ask(PersonalTopic.Schedule);
        return null;
    }
}
