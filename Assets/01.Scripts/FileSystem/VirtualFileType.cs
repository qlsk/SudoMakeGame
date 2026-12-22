// 가상 파일의 종류(ls에서 종류마다 색이 다름)
public enum VirtualFileType
{
    File, // 일반 파일(흰색)
    Directory, // 폴더(파란색)
    Executable, // 실행 파일(초록색)
    Shortcut, // 바로가기(하늘색)
    Archive, // 압축 파일(빨간색)
    Media, // 이미지, 미디어(보라색)
}
