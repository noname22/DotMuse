namespace DotPilot.Core.Abstractions.Services;

public interface IFileSystemService
{
    bool FileExists(string path);
    bool DirectoryExists(string path);
    void CreateEmptyFile(string path);
    void CreateDirectory(string path);
    void MoveFile(string source, string destination);
    void MoveDirectory(string source, string destination);
    void DeleteFile(string path);
    void DeleteDirectory(string path, bool recursive);
    void CopyFile(string source, string destination, bool overwrite);
    void CopyDirectory(string source, string destination);
    IEnumerable<string> GetFiles(string path);
    IEnumerable<string> GetDirectories(string path);
}
