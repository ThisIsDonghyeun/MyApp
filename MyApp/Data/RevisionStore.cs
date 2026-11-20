using MyApp.Models;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace MyApp.Data
{
    // 버전 이력. 실행 파일 안에 포함된 Assets/revisions.json 을 읽는다.
    //
    // DB 가 아니라 파일(리소스)로 둔 이유:
    //  - 이력은 "프로그램 코드의 변경 기록"이라 소스와 같이 관리(커밋)되어야 한다.
    //  - DB 는 내 공부 기록(사용자 데이터)용. DB 를 지우거나 다른 PC 로 옮겨도 이력은 프로그램과 함께 따라가야 한다.
    //
    // 새 버전 추가: revisions.json 맨 아래에 항목 하나 추가 (+ MyApp.csproj 의 <Version> 도 같은 값으로)
    public class RevisionStore
    {
        private const string ResourcePath = "pack://application:,,,/MyApp;component/Assets/revisions.json";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // 최신 버전이 맨 앞
        public List<RevisionModel> All { get; }

        public RevisionModel Current => All.First();

        public RevisionStore()
        {
            using Stream stream = Application.GetResourceStream(new Uri(ResourcePath)).Stream;
            List<RevisionModel> list = JsonSerializer.Deserialize<List<RevisionModel>>(stream, JsonOptions) ?? new List<RevisionModel>();

            // 파일은 오래된 순서로 적고, 화면에는 최신 순서로
            list.Reverse();
            if (list.Count == 0)
                list.Add(new RevisionModel { Version = "0.0.0" });

            list[0].IsCurrent = true;
            All = list;
        }
    }
}