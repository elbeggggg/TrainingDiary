using System.Security.Cryptography;
using System.Text;

namespace TrainingDiary.Client;

internal sealed class SessionFile(Uri server)
{
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TrainingDiary", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.AbsoluteUri))) + ".session");

    public string? Read()
    {
        try
        {
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(_path), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or CryptographicException)
        {
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new DiaryApiException("Не удалось прочитать сохранённый сеанс. Проверь доступ к папке профиля. Код: SESSION_READ.");
        }
    }

    public void Save(string token)
    {
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new DiaryApiException("Не удалось сохранить сеанс. Проверь доступ к папке профиля. Код: SESSION_WRITE.");
        }
        finally
        {
            DeleteFile(temporary);
        }
    }

    public void Clear() => DeleteFile(_path);

    private static void DeleteFile(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A revoked or expired token is rejected by the server even if Windows retains the file.
        }
    }
}
