namespace VBrowser.Core;

public static class PrivateSessionCleanup
{
    // Retire inactive profiles while locked, then delete outside the session lock.
    public static void Run(string lockFile,params string[] folders)
    {
        var retired=new List<string>();
        try{
            using var guard=new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            foreach(var input in folders){
                var folder=Path.GetFullPath(input);var parent=Path.GetDirectoryName(folder)!;
                if(!Directory.Exists(parent))continue;
                var prefix=Path.GetFileName(folder)+".retired-";
                retired.AddRange(Directory.EnumerateDirectories(parent,prefix+"*",SearchOption.TopDirectoryOnly)
                    .Where(path=>Guid.TryParseExact(Path.GetFileName(path)[prefix.Length..],"N",out _)));
                if(!Directory.Exists(folder))continue;
                var target=Path.Combine(parent,prefix+Guid.NewGuid().ToString("N"));
                Directory.Move(folder,target);retired.Add(target);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        foreach(var folder in retired)try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
