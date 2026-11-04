SET NOCOUNT ON;
USE HoTroSinhVienDb;

-- TEST 1: Trigger T1 phai CHAN tao ho so sinh vien cho tai khoan ADMIN
BEGIN TRAN;
BEGIN TRY
INSERT INTO users (username, email, password_hash, role, full_name)
    VALUES ('admin_test', 'admin_test@example.com', 'x', 'ADMIN', N'Quản trị thử');
    DECLARE @adminId BIGINT = SCOPE_IDENTITY();
INSERT INTO student_profiles (user_id, cohort) VALUES (@adminId, N'CT8');
PRINT 'TEST 1 SAI: trigger khong chan';
END TRY
BEGIN CATCH
PRINT 'TEST 1 DUNG - loi ' + CAST(ERROR_NUMBER() AS VARCHAR(10)) + ': ' + ERROR_MESSAGE();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;

-- TEST 2: CHECK chk_users_role phai CHAN vai tro khong hop le
BEGIN TRAN;
BEGIN TRY
INSERT INTO users (username, email, password_hash, role, full_name)
    VALUES ('gv_test', 'gv_test@example.com', 'x', 'TEACHER', N'Giảng viên thử');
    PRINT 'TEST 2 SAI: CHECK khong chan';
END TRY
BEGIN CATCH
PRINT 'TEST 2 DUNG - loi ' + CAST(ERROR_NUMBER() AS VARCHAR(10));
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;

-- TEST 3: Tai khoan STUDENT tao ho so binh thuong; created_at tu dien gio VN
BEGIN TRAN;
INSERT INTO users (username, email, password_hash, full_name)
VALUES ('CT080999', 'ct080999@actvn.edu.vn', 'x', N'Sinh viên thử');
DECLARE @studentId BIGINT = SCOPE_IDENTITY();
INSERT INTO student_profiles (user_id, cohort) VALUES (@studentId, N'CT8');
SELECT u.user_id, u.username, u.role, u.status, u.created_at, p.cohort
FROM users u JOIN student_profiles p ON p.user_id = u.user_id
WHERE u.user_id = @studentId;

-- TEST 6: Sinh vien dung email khac email truong -> bi CHAN
BEGIN TRAN;
BEGIN TRY
INSERT INTO users (username, email, password_hash, full_name)
    VALUES ('CT080997', 'ct080997@gmail.com', 'x', N'SV sai email');
    PRINT 'TEST 6 SAI: CHECK khong chan email ngoai truong';
END TRY
BEGIN CATCH
PRINT 'TEST 6 DUNG - loi ' + CAST(ERROR_NUMBER() AS VARCHAR(10));
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;