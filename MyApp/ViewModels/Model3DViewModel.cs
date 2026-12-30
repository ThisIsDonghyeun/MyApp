using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HelixToolkit.Wpf;
using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using MyApp.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace MyApp.ViewModels
{
    // 3D 뷰어 화면 (HelixToolkit). 왼쪽: STL 목록 + 업로드 / 샘플 넣기, 오른쪽: 3D 화면.
    //
    // 흐름: 목록에서 파일 선택 → 작업 스레드에서 STL 읽기(StLReader) → 메쉬를 Freeze 해서 UI 스레드로 → 색을 입혀 CurrentModel
    //  - Freeze: WPF 3D 객체는 만든 스레드에서만 쓸 수 있는데, Freeze 하면 읽기 전용이 되어 다른 스레드에서도 쓸 수 있다.
    //  - 색을 바꿀 때는 파일을 다시 읽지 않고, 읽어 둔 메쉬에 재질(Material)만 새로 입힌다.
    public partial class Model3DViewModel : PageViewModelBase
    {
        public PageRequest Request { get; }

        public ObservableCollection<Model3DFileModel> Files { get; } = new ObservableCollection<Model3DFileModel>();

        // 모델 색 (칩으로 고름)
        public List<ModelColorOption> ColorOptions { get; } = new List<ModelColorOption>
        {
            new("Steel", Color.FromRgb(0x90, 0xA4, 0xAE)),
            new("Purple", Color.FromRgb(0x7E, 0x57, 0xC2)),
            new("Teal", Color.FromRgb(0x26, 0xA6, 0x9A)),
            new("Orange", Color.FromRgb(0xFF, 0x8A, 0x3D)),
            new("Gold", Color.FromRgb(0xD4, 0xAF, 0x37)),
            new("White", Color.FromRgb(0xEC, 0xEF, 0xF1)),
        };

        [ObservableProperty]
        private Model3DFileModel? _selectedFile;

        // 3D 화면에 그릴 모델 (View 의 code-behind 가 ModelVisual3D.Content 에 넣는다)
        [ObservableProperty]
        private Model3D? _currentModel;

        [ObservableProperty]
        private ModelColorOption _selectedColor;

        [ObservableProperty]
        private bool _showGrid = true;

        [ObservableProperty]
        private bool _showAxes = true;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private bool _isEmpty;

        // eDrawings(easm) → STL 변환 중 (3D 화면 위에 안내)
        [ObservableProperty]
        private bool _isConverting;

        [ObservableProperty]
        private string _convertText = string.Empty;

        // 선택한 모델 정보 (삼각형 수, 크기)
        [ObservableProperty]
        private string _modelInfo = string.Empty;

        [ObservableProperty]
        private string _subTitle = string.Empty;

        public bool HasTopic => Request.Topic != null;

        // 모델이 바뀌거나 [맞춤] 을 누르면 View 가 카메라를 모델에 맞춘다
        public event Action? ZoomRequested;

        // 읽어 둔 메쉬 (Freeze 됨)
        private List<MeshGeometry3D> _meshes = new List<MeshGeometry3D>();

        public Model3DViewModel(PageRequest request)
        {
            Request = request;
            Title = "3D Viewer";
            _selectedColor = ColorOptions[1];
        }

        public override void Load() => Reload(SelectedFile?.FilePath);

        // 목록 다시 읽기. selectPath 가 있으면 그 파일을 선택
        private void Reload(string? selectPath)
        {
            Host.Worker.Run(Host.Models3D.GetAll, list =>
            {
                Files.Clear();
                foreach (Model3DFileModel file in list)
                    Files.Add(file);

                IsEmpty = Files.Count == 0;
                SubTitle = $"STL 파일 {Files.Count}개 · 끌어다 놓거나 [업로드] 로 추가";

                SelectedFile = Files.FirstOrDefault(f => f.FilePath == selectPath) ?? Files.FirstOrDefault();
                if (SelectedFile == null)
                    ClearModel();
            });
        }

        partial void OnSelectedFileChanged(Model3DFileModel? value)
        {
            if (value != null)
                LoadModel(value);
        }

        partial void OnSelectedColorChanged(ModelColorOption value) => BuildModel();

        private void LoadModel(Model3DFileModel file)
        {
            IsLoading = true;
            string path = file.FilePath;

            Host.Worker.Run(() => ReadMeshes(path), meshes =>
            {
                IsLoading = false;
                if (SelectedFile?.FilePath != path)
                    return;     // 읽는 동안 다른 파일을 골랐으면 버림

                _meshes = meshes;
                BuildModel();
                ZoomRequested?.Invoke();
                Host.Log.Write("3D", $"모델 열기: {file.Name} ({ModelInfo})");
            },
            ex =>
            {
                IsLoading = false;
                ClearModel();
                Host.Toast.Enqueue("STL 파일을 읽을 수 없습니다");
            });
        }

        // 작업 스레드에서 실행
        private static List<MeshGeometry3D> ReadMeshes(string path)
        {
            var reader = new StLReader { Freeze = true };
            using FileStream stream = File.OpenRead(path);
            Model3DGroup group = reader.Read(stream);

            return group.Children.OfType<GeometryModel3D>()
                        .Select(g => g.Geometry)
                        .OfType<MeshGeometry3D>()
                        .ToList();
        }

        // 읽어 둔 메쉬에 지금 고른 색을 입혀서 모델을 만든다
        private void BuildModel()
        {
            if (_meshes.Count == 0)
                return;

            Material material = MaterialHelper.CreateMaterial(SelectedColor.Color);
            var group = new Model3DGroup();
            foreach (MeshGeometry3D mesh in _meshes)
                group.Children.Add(new GeometryModel3D(mesh, material) { BackMaterial = material });
            group.Freeze();

            CurrentModel = group;

            Rect3D bounds = group.Bounds;
            int triangles = _meshes.Sum(m => m.TriangleIndices.Count / 3);
            ModelInfo = $"삼각형 {triangles:N0}개 · 크기 {bounds.SizeX:0.#} × {bounds.SizeY:0.#} × {bounds.SizeZ:0.#}";
        }

        private void ClearModel()
        {
            _meshes = new List<MeshGeometry3D>();
            CurrentModel = null;
            ModelInfo = string.Empty;
        }

        [RelayCommand]
        private async Task Upload()
        {
            if (!await EnsureLoginAsync())
                return;

            var dialog = new OpenFileDialog
            {
                Title = "3D 파일 선택 (STL · eDrawings)",
                Filter = "3D 파일 (STL, eDrawings easm · eprt)|*.stl;*.easm;*.eprt|STL 파일|*.stl|eDrawings 파일|*.easm;*.eprt|모든 파일|*.*",
                Multiselect = true,
                InitialDirectory = Directory.Exists(Data.ModelStore.BundledFolder) ? Data.ModelStore.BundledFolder : string.Empty,
            };
            if (dialog.ShowDialog() == true)
                ImportFiles(dialog.FileNames);
        }

        // 업로드 / 끌어다 놓기 공통. STL 은 그대로, eDrawings 파일(easm · eprt)은 STL 로 바꿔서 올린다
        public async void ImportFiles(IEnumerable<string> paths)
        {
            List<string> all = paths.ToList();
            List<string> stlFiles = all.Where(p => Path.GetExtension(p).Equals(".stl", StringComparison.OrdinalIgnoreCase)).ToList();
            List<string> eDrawings = all.Where(EDrawingsConverter.CanConvert).ToList();
            if (stlFiles.Count == 0 && eDrawings.Count == 0)
            {
                Host.Toast.Enqueue("STL 또는 eDrawings(easm · eprt) 파일만 올릴 수 있습니다");
                return;
            }
            if (!await EnsureLoginAsync())
                return;

            stlFiles.AddRange(await ConvertEDrawingsAsync(eDrawings));
            if (stlFiles.Count == 0)
                return;

            Host.Worker.Run(() => stlFiles.Select(Host.Models3D.Import).ToList(), imported =>
            {
                Host.Log.Write("3D", $"STL 업로드 {imported.Count}개: {string.Join(", ", imported.Select(Path.GetFileName))}");
                Host.Toast.Enqueue($"STL {imported.Count}개를 올렸습니다");
                Reload(imported.Last());
            });
        }

        // eDrawings 파일 → 임시 폴더의 "원래이름.stl" (목록 이름이 원래 파일 이름이 되도록). 실패한 파일은 건너뛰고 알림
        private async Task<List<string>> ConvertEDrawingsAsync(List<string> files)
        {
            var converted = new List<string>();
            if (files.Count == 0)
                return converted;
            if (!EDrawingsConverter.IsInstalled)
            {
                Host.Toast.Enqueue("easm · eprt 를 STL 로 바꾸려면 eDrawings 가 설치되어 있어야 해요");
                return converted;
            }

            string folder = Path.Combine(Path.GetTempPath(), "MyApp-eDrawings");
            Directory.CreateDirectory(folder);
            IsConverting = true;
            try
            {
                foreach (string file in files)
                {
                    string name = Path.GetFileName(file);
                    ConvertText = $"eDrawings 로 STL 변환 중… {name}";
                    string target = Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + ".stl");
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        await EDrawingsConverter.ConvertToStlAsync(file, target);
                        converted.Add(target);
                        Host.Log.Write("3D", $"eDrawings → STL: {name} ({new FileInfo(target).Length / 1024:N0}KB, {watch.Elapsed.TotalSeconds:0.0}초)");
                    }
                    catch (Exception ex)
                    {
                        Host.Log.Error("3D", $"eDrawings 변환 실패: {name}", ex);
                        Host.Toast.Enqueue($"{name}: {ex.Message}");
                    }
                }
            }
            finally
            {
                IsConverting = false;
                ConvertText = string.Empty;
            }
            return converted;
        }

        // 샘플 도형(코드로 생성) + 샘플 부품을 목록에 넣기
        [RelayCommand]
        private async Task AddSamples()
        {
            if (!await EnsureLoginAsync())
                return;

            Host.Worker.Run(Host.Models3D.AddSamples, added =>
            {
                Host.Log.Write("3D", $"샘플 넣기: {added}개");
                Host.Toast.Enqueue(added > 0 ? $"샘플 {added}개를 넣었습니다" : "샘플이 이미 모두 있습니다");
                Reload(SelectedFile?.FilePath);
            });
        }

        [RelayCommand]
        private async Task Delete(Model3DFileModel file)
        {
            if (!await EnsureLoginAsync())
                return;

            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "모델 삭제",
                Message = $"'{file.Name}' 모델을 삭제할까요?",
                ConfirmText = "삭제",
                Icon = "DeleteOutline",
            });
            if (!confirmed)
                return;

            Host.Worker.Run(() => Host.Models3D.Delete(file.FilePath), () =>
            {
                Host.Log.Write("3D", $"모델 삭제: {file.Name}");
                Host.Toast.Enqueue("삭제했습니다");
                Reload(SelectedFile == file ? null : SelectedFile?.FilePath);
            });
        }

        [RelayCommand]
        private void ZoomFit() => ZoomRequested?.Invoke();

        // 메뉴 "3D" 항목의 공부 기록으로
        [RelayCommand]
        private void OpenEntries()
        {
            if (Request.Topic != null)
                Host.Navigator.Go(PageRequest.TopicEntries(Request.Topic));
        }
    }

    // 모델 색 하나
    public record ModelColorOption(string Name, Color Color)
    {
        public SolidColorBrush Brush { get; } = new SolidColorBrush(Color);
    }
}
