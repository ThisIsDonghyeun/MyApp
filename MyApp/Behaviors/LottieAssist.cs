using LottieSharp.WPF;
using System.Windows;

namespace MyApp.Behaviors
{
    // Lottie 를 XAML 바인딩으로 재생/정지하기 위한 첨부 속성.
    //
    //   IsPlaying  : true 면 재생, false 면 정지 (메뉴 아이콘처럼 "올려 둔 동안만 움직임")
    //     예) behaviors:LottieAssist.IsPlaying="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=TabItem}}"
    //
    //   ReplayWhen : true 가 될 때마다 처음부터 다시 재생, false 일 때는 아무것도 안 함
    //     → AutoPlay + RepeatCount="0" 과 같이 쓰면 "한 번 재생하고 마지막 장면으로 멈춰 있다가, 올리면 다시"
    //     예) 갤러리 타일, 버튼 클릭 효과
    public static class LottieAssist
    {
        public static readonly DependencyProperty IsPlayingProperty =
            DependencyProperty.RegisterAttached("IsPlaying", typeof(bool), typeof(LottieAssist),
                new PropertyMetadata(false, OnIsPlayingChanged));

        public static bool GetIsPlaying(DependencyObject element) => (bool)element.GetValue(IsPlayingProperty);

        public static void SetIsPlaying(DependencyObject element, bool value) => element.SetValue(IsPlayingProperty, value);

        private static void OnIsPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not LottieAnimationView view)
                return;

            if ((bool)e.NewValue)
                view.PlayAnimation();
            else
                view.StopAnimation();
        }

        public static readonly DependencyProperty ReplayWhenProperty =
            DependencyProperty.RegisterAttached("ReplayWhen", typeof(bool), typeof(LottieAssist),
                new PropertyMetadata(false, OnReplayWhenChanged));

        public static bool GetReplayWhen(DependencyObject element) => (bool)element.GetValue(ReplayWhenProperty);

        public static void SetReplayWhen(DependencyObject element, bool value) => element.SetValue(ReplayWhenProperty, value);

        private static void OnReplayWhenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LottieAnimationView view && (bool)e.NewValue)
            {
                view.StopAnimation();
                view.PlayAnimation();
            }
        }
    }
}
