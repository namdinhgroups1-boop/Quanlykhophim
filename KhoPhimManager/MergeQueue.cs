namespace KhoPhimManager;

// Owned by the WPF dispatcher. No background polling, disk I/O or UI dependencies.
public sealed record MergeJob(string Folder,string OwnerFolder,string OwnerKey,MergeOptions Options);
public sealed class MergeQueue
{
    readonly List<MergeJob> pending=new();
    public IReadOnlyList<MergeJob> Pending=>pending;
    public MergeJob? Active {get;private set;}
    static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static bool Under(string path,string root)=>Same(path,root)||path.StartsWith(root+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    public bool Contains(string folder)=>Active is { } a&&Same(a.Folder,folder)||pending.Any(j=>Same(j.Folder,folder));
    public bool Owns(string path)=>Active is { } a&&Under(path,a.OwnerFolder)||pending.Any(j=>Under(path,j.OwnerFolder));
    public bool ActiveOwns(string path)=>Active is { } a&&Under(path,a.OwnerFolder);
    public bool Enqueue(MergeJob job){if(Contains(job.Folder))return false;pending.Add(job);return true;}
    public MergeJob? Take(){if(Active!=null||pending.Count==0)return null;Active=pending[0];pending.RemoveAt(0);return Active;}
    public bool Remove(string folder)=>pending.RemoveAll(j=>Same(j.Folder,folder))>0;
    public void ClearPending()=>pending.Clear();
    public void Complete()=>Active=null;
    public int PositionForOwner(string owner){int i=pending.FindIndex(j=>Same(j.OwnerFolder,owner));return i<0?0:i+1;}
}
