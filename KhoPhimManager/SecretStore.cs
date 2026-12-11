using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace KhoPhimManager;
// Windows DPAPI, scoped to the current Windows user. No external package or plaintext key in settings.
public static class SecretStore{
    [StructLayout(LayoutKind.Sequential)] struct Blob{public int Size;public IntPtr Data;}
    [DllImport("crypt32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern bool CryptProtectData(ref Blob input,string? description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
    [DllImport("crypt32.dll",SetLastError=true)] static extern bool CryptUnprotectData(ref Blob input,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    static byte[] Transform(byte[] bytes,bool protect){var input=new Blob{Size=bytes.Length,Data=Marshal.AllocHGlobal(bytes.Length)};Blob output=default;try{Marshal.Copy(bytes,0,input.Data,bytes.Length);bool ok=protect?CryptProtectData(ref input,null,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output):CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);if(!ok)throw new System.ComponentModel.Win32Exception();var result=new byte[output.Size];Marshal.Copy(output.Data,result,0,result.Length);return result;}finally{for(int i=0;i<input.Size;i++)Marshal.WriteByte(input.Data,i,0);Marshal.FreeHGlobal(input.Data);if(output.Data!=IntPtr.Zero)LocalFree(output.Data);}}
    static string PathFor(string provider,string baseUrl)=>Path.Combine(Settings.DataDirectory,provider=="custom"?"custom-"+FilmOnline.Key(FilmOnline.CustomBase(baseUrl))+".key.dpapi":provider=="openai"?"openai.key.dpapi":"gemini.key.dpapi");
    public static string Read(string provider,string baseUrl=""){try{return Encoding.UTF8.GetString(Transform(File.ReadAllBytes(PathFor(provider,baseUrl)),false));}catch{return "";}}
    public static void Save(string provider,string key,string baseUrl=""){var path=PathFor(provider,baseUrl);Directory.CreateDirectory(Settings.DataDirectory);if(string.IsNullOrWhiteSpace(key)){File.Delete(path);return;}var temp=path+".tmp";File.WriteAllBytes(temp,Transform(Encoding.UTF8.GetBytes(key.Trim()),true));File.Move(temp,path,true);}
}
