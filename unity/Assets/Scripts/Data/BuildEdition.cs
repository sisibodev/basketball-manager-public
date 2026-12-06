namespace Basketball.Unity.Data
{
    // 빌드 종류. 지인 빌드는 BuildTools가 FRIENDS_BUILD 정의를 붙여 만든다 (-edition friends). 에디터와 내 빌드는 정의 없이 돈다.
    // 공개판은 PUBLIC_BUILD 정의로 돈다: -edition public 빌드, 그리고 공개 저장소로 내보낸 프로젝트 (tools/export-public.ps1이 프로젝트 정의에 넣는다)
    public static class BuildEdition
    {
#if FRIENDS_BUILD
        private const bool BuiltForFriends = true;
#else
        private const bool BuiltForFriends = false;
#endif

#if PUBLIC_BUILD
        private const bool BuiltPublic = true;
#else
        private const bool BuiltPublic = false;
#endif

        public static bool? Override { get; set; }   // 테스트가 지인 빌드를 흉내 낼 때

        public static bool IsFriends => Override ?? BuiltForFriends;

        public static bool? PublicOverride { get; set; }   // 테스트가 공개판을 흉내 낼 때

        // 공개판: 실제 리그 데이터(팩·연도 자료·구단 그림)가 없다. 새 커리어는 가상 리그만 고른다 (LeaguePacks)
        public static bool IsPublic => PublicOverride ?? BuiltPublic;
    }
}
