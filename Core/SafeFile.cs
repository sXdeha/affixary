namespace Lens;

// The one way a record is written. It is complete under another name first, then one rename puts it in place, so a stop at any
// moment leaves either the old record or the new one.
public static class SafeFile {
    public static void Write(string path,ReadOnlySpan<byte> bytes,bool replace=true,string? temp=null){
        temp??=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
                stream.Write(bytes);stream.Flush(true);
            }
            Patient(()=>{File.Move(temp,path,replace);return true;});
        }finally{
            try{File.Delete(temp);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
    }
    public static byte[] Read(string path)=>Patient(()=>File.ReadAllBytes(path));
    // A virus scanner or a backup program may hold a file for a moment. A third of a second is waited before that counts as an error.
    public static T Patient<T>(Func<T> act){
        for(int attempt=0;;attempt++)
            try{return act();}
            catch(Exception e) when(attempt<4 && e is (IOException and not (FileNotFoundException or DirectoryNotFoundException)) or UnauthorizedAccessException){Thread.Sleep(20<<attempt);}
    }
}
