// upgrade에서 레벨을 쌓는 항목의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum UpgradeType
{
    Planning = 0, // 기획
    Marketing = 1, // 홍보
    CodingPractice = 2, // 코딩 연습
    Outsourcing = 3, // 외주
    QualityAssurance = 4, // QA
    OpenSource = 5, // 오픈 소스 기여자
    Cpu = 6, // CPU
    Ram = 7, // RAM
    Gpu = 8, // GPU
    ErgonomicChair = 9, // 인체공학 의자
    ModelOptimization = 10, // 모델 경량화
    Hdd = 11, // HDD(코드 한계치)
    Whiteboard = 12, // 화이트보드(아이디어 한계치)
    Nas = 13, // NAS(패키지 한계치)
    CloudStorage = 14, // 클라우드 스토리지(에셋 한계치)
    MechanicalKeyboard = 15, // 기계식 키보드(코딩력 한계치)
    MeetingRoom = 16, // 회의실 확장(기획력 한계치)
    AdChannel = 17, // 광고 채널(홍보력 한계치)
    StudyGroup = 18, // 사내 스터디
    PrivateStudio = 19, // 1인 작업실
    EspressoMachine = 20, // 에스프레소 머신
    NoiseCancelingHeadphones = 21, // 노이즈 캔슬링 헤드폰
    Modularization = 22, // 모듈화
    TestAutomation = 23, // 테스트 자동화
    CommunityManager = 24, // 커뮤니티 매니저
    MerchandiseStore = 25, // 굿즈 스토어
    TrailerProduction = 26, // 트레일러 제작
    SaleEvent = 27, // 세일 이벤트
    CodeReview = 28, // 코드 리뷰
    CrunchMode = 29, // 크런치 모드
    BuildCache = 30, // 빌드 캐시
    LogCollection = 31, // 로그 수집
    AbTest = 32, // A/B 테스트
    ResearchLab = 33, // 연구소
    Patent = 34, // 특허
    CompilerOptimization = 35, // 컴파일러 최적화
    EngineDevelopment = 36, // 엔진 개발
    EngineLicense = 37, // 엔진 라이선스
    PackageRegistry = 38, // 사설 패키지 저장소(모듈 한계치)
    FanForum = 39, // 팬 포럼(평판 한계치)
    PreorderPage = 40, // 사전 예약 페이지(위시리스트 한계치)
    TestServer = 41, // 테스트 서버(테스트 케이스 한계치)
    DataWarehouse = 42, // 데이터 웨어하우스(플레이 데이터 한계치)
    ResearchWing = 43, // 연구동(연구 한계치)
    EngineRepository = 44, // 엔진 저장소(엔진 한계치)
    ReleaseNotes = 45, // 릴리스 노트
    BugTriage = 46, // 버그 분류
    Mouse = 47, // 마우스(클릭으로 활성 pane 전환, 휠로 스크롤)
}
