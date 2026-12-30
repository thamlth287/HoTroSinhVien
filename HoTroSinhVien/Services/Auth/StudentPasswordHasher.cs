using HoTroSinhVien.Entities;
using Microsoft.AspNetCore.Identity;
using Sodium;

namespace HoTroSinhVien.Services.Auth;

// Cho phép triển khai bộ đọc trước khi bật ghi Argon2id trên tất cả máy chủ.
public sealed class StudentPasswordHasher(bool useArgon2id) : PasswordHasher<User>
{
    public override string HashPassword(User user, string password) =>
        useArgon2id
            ? PasswordHash.ArgonHashString(password, PasswordHash.StrengthArgon.Interactive)
            : base.HashPassword(user, password);

    public override PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
    {
        if (hashedPassword.StartsWith("$argon2id$", StringComparison.Ordinal))
            return PasswordHash.ArgonHashStringVerify(hashedPassword, providedPassword)
                ? PasswordVerificationResult.Success : PasswordVerificationResult.Failed;

        try
        {
            var result = base.VerifyHashedPassword(user, hashedPassword, providedPassword);
            return useArgon2id && result == PasswordVerificationResult.Success
                ? PasswordVerificationResult.SuccessRehashNeeded : result;
        }
        catch (FormatException)
        {
            return PasswordVerificationResult.Failed;
        }
    }
}
