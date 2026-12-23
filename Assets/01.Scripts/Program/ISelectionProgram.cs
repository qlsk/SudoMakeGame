// 방향키로 항목을 고르는 프로그램(IProgram과 함께 구현하면 누르고 있는 동안 계속 이동)
public interface ISelectionProgram
{
    // 고른 항목을 위(-1)나 아래(1)로 옮긴다
    void MoveSelection(int direction);
}
