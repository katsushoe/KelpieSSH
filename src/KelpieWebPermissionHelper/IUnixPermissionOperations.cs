namespace KelpieWebPermissionHelper;

public interface IUnixPermissionOperations
{
    string RealPath(string path);

    bool DirectoryExists(string path);

    void CreateDirectory(string path);

    bool FileExists(string path);

    bool IsRegularFile(string path);

    bool IsSymbolicLink(string path);

    IEnumerable<string> EnumerateFileSystemEntries(string path);

    (uint Uid, uint Gid) GetOwnerIds(string path);

    (uint Uid, uint Gid) GetSudoUserIds();

    void WriteAllBytes(string path, byte[] data);

    Stream OpenRead(string path);

    Stream OpenWrite(string path);

    void AppendAllText(string path, string content);

    byte[] ReadAllBytes(string path);

    void MoveFileOverwrite(string sourcePath, string destinationPath);

    void DeleteFileIfExists(string path);

    uint ResolveUserId(string owner);

    uint ResolveGroupId(string group);

    /// <summary>Returns the user name for <paramref name="uid"/>, or the number when no account has it.</summary>
    string GetUserName(uint uid);

    /// <summary>Returns the group name for <paramref name="gid"/>, or the number when no group has it.</summary>
    string GetGroupName(uint gid);

    void ChangeOwner(string path, uint uid, uint gid);

    void ChangeMode(string path, uint mode);

    string GetMode(string path);
}
