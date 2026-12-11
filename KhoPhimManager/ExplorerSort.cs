using System.IO;
using System.Runtime.InteropServices;
namespace KhoPhimManager;
public static class ExplorerSort
{
    public static (string Sort,bool Descending)? Parse(string? value) {
        if(string.IsNullOrWhiteSpace(value)) return null;
        string s=value.Replace("prop:","",StringComparison.OrdinalIgnoreCase).Split(';')[0].Trim();
        bool desc=s.StartsWith('-'); s=s.TrimStart('+','-');
        string? sort=s.ToLowerInvariant() switch { "system.itemnamedisplay" or "system.itemnamedisplaywithoutextension" or "system.filename" or "system.foldernamedisplay"=>"name", "system.datemodified"=>"modified", "system.datecreated"=>"created", _=>null };
        return sort is null?null:(sort,desc);
    }
    // Call from an STA thread. Read only: never change Explorer settings.
    public static (string Sort,bool Descending)? Read(string root) {
        if(!OperatingSystem.IsWindows()||string.IsNullOrWhiteSpace(root)) return null;
        object? shell=null, windows=null;
        try {
            var type=Type.GetTypeFromProgID("Shell.Application"); if(type is null) return null;
            shell=Activator.CreateInstance(type); if(shell is null) return null;
            windows=((dynamic)shell).Windows(); int count=(int)((dynamic)windows).Count;
            for(int i=0;i<count;i++) {
                object? w=null,doc=null,folder=null,self=null;
                try {
                    w=((dynamic)windows).Item(i); if(w is null) continue;
                    doc=((dynamic)w).Document; folder=((dynamic)doc).Folder; self=((dynamic)folder).Self;
                    string path=(string)((dynamic)self).Path;
                    if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)),Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)),StringComparison.OrdinalIgnoreCase)) continue;
                    return Parse((string)((dynamic)doc).SortColumns);
                } catch { } finally { Release(self); Release(folder); Release(doc); Release(w); }
            }
        } catch { } finally { Release(windows); Release(shell); }
        return null;
    }
    static void Release(object? obj) { if(obj!=null&&Marshal.IsComObject(obj)) try { Marshal.ReleaseComObject(obj); } catch { } }
}
