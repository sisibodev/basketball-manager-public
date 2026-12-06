// netstandard2.1에는 이 타입이 없어 C# 9 init 접근자를 쓰려면 직접 선언해야 한다 (Unity에서도 같은 방식)
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
