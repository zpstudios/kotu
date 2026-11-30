using KOTU.Core.Routing;

namespace KOTU.Core.Contracts;

/// <summary>정상 열기가 이미 계산한 숫자만 전달한다. 암호와 내부 목록은 포함하지 않는다.</summary>
public sealed record OpenedArchiveDetails(string Path, ExplorerFileIdentity Identity, long UncompressedSize);

public interface IArchiveDetailsSource
{
    event Action<OpenedArchiveDetails>? ArchiveDetailsAvailable;
}
