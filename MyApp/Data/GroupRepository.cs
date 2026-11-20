using MyApp.Models;

namespace MyApp.Data
{
    // MenuGroups 테이블 (오른쪽 탭 메뉴의 그룹: WPF, HTR ...)
    public class GroupRepository
    {
        public AppDatabase Db { get; }

        public GroupRepository(AppDatabase db)
        {
            Db = db;
        }

        public List<StudyGroupModel> GetAll()
        {
            return Db.Query("SELECT Id, Name, Icon, SortOrder FROM MenuGroups ORDER BY SortOrder, Id", r => new StudyGroupModel
            {
                Id = r.GetInt64(0),
                Name = r.GetString(1),
                Icon = r.GetString(2),
                SortOrder = r.GetInt32(3),
            });
        }

        // 메뉴 아이콘 변경 (Assets/Lottie/Menu/<icon>.json, 목록은 LottieIconCatalog)
        public void SetIcon(long id, string icon)
        {
            Db.Execute("UPDATE MenuGroups SET Icon = @i WHERE Id = @id", ("@i", icon), ("@id", id));
        }

        // 그룹 이름 변경 (그 그룹의 항목들도 같이). 같은 이름이 있으면 예외
        public void Rename(long id, string oldName, string newName)
        {
            Db.Execute("UPDATE MenuGroups SET Name = @n WHERE Id = @id", ("@n", newName), ("@id", id));
            Db.Execute("UPDATE Topics SET GroupName = @n WHERE GroupName = @old", ("@n", newName), ("@old", oldName));
        }
    }
}