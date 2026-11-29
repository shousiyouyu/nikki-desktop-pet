using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

// Keys are encrypted for this Windows user and bound to the exact API endpoint.
internal static class OpenAIKeyStore
{
    private static string PathFor(ChatConnection connection){return Path.Combine(ChatFiles.DirectoryPath,"Keys",ChatFiles.Hash(connection.Scope)+".token");}
    private static bool IsLegacyOpenAI(ChatConnection c)
    {
        return String.Equals(c.Scope,"https://api.openai.com/v1/responses",StringComparison.OrdinalIgnoreCase)||String.Equals(c.Scope,"https://api.openai.com/v1/chat/completions",StringComparison.OrdinalIgnoreCase);
    }
    public static string Get(ChatConnection connection)
    {
        try
        {
            string path=PathFor(connection);
            if(File.Exists(path))return Decode(File.ReadAllBytes(path));
            if(IsLegacyOpenAI(connection))
            {
                string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeycatDesktop","openai.token");
                if(File.Exists(legacy))return Decode(File.ReadAllBytes(legacy));
                return Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            }
            return null;
        }
        catch(CryptographicException){return null;}
        catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }
    private static string Decode(byte[] bytes){return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser));}
    public static void Save(ChatConnection connection,string value)
    {
        if(String.IsNullOrWhiteSpace(value))throw new InvalidOperationException("API 密钥不能为空。");
        string path=PathFor(connection);Directory.CreateDirectory(Path.GetDirectoryName(path));
        byte[] bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()),null,DataProtectionScope.CurrentUser);
        string temp=path+".tmp";File.WriteAllBytes(temp,bytes);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    public static void Delete(ChatConnection connection)
    {
        string path=PathFor(connection);if(File.Exists(path))File.Delete(path);
        if(IsLegacyOpenAI(connection))
        {
            string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeycatDesktop","openai.token");if(File.Exists(legacy))File.Delete(legacy);
        }
    }
    public static bool IsConfigured(ChatConnection c){return !String.IsNullOrWhiteSpace(Get(c));}
}
