// =============================================================
// 画面に表示する文言（すべてここにまとめる、企画書 12.3）
// =============================================================
using Sugoroku.Core;

namespace Sugoroku.View
{
    public static class Texts
    {
        public const string Title = "凄六 ～芯から漲る～（仮）";
        public const string Play = "Play";

        public const string MenuStart = "ゲーム開始";
        public const string MenuSettings = "設定";
        public const string MenuRules = "ルール説明";
        public const string MenuQuit = "ゲーム終了";
        public const string Back = "戻る";

        public const string SetupTitle = "プレイヤー人数";
        public static string PlayerCount(int n) => $"{n}人";

        public const string SettingsBody = "音量・操作設定は準備中です。";

        public const string RulesBody =
            "【作成フェーズ】\n" +
            "自分のスタートからゴールまで、マスカードを置いて道を作ります。\n" +
            "自分の道の先にだけ置けます。他の人が置いたカードも、つながれば自分の道です。\n" +
            "置いたら1枚引きます。全員の道ができたら、すごろくフェーズへ。\n\n" +
            "【すごろくフェーズ】\n" +
            "サイコロを振って道を進みます。来た道には戻れません。分岐では道を選べます。\n" +
            "最初にゴールした人の勝ち。\n\n" +
            "【操作】\n" +
            "左クリック：カードを置く／ドラッグ：画面を動かす／ホイール：拡大縮小\n" +
            "右クリック・Rキー：回転／1〜9キー：手札を選ぶ／Tabキー：全体表示\n" +
            "Spaceキー：サイコロを振る";

        public const string Rotate = "回転 (R)";
        public const string Pass = "パス";
        public const string Overview = "全体表示 (Tab)";
        public const string Roll = "サイコロを振る (Space)";
        public const string Again = "もう一度";
        public const string ToMenu = "メニューへ";

        public static string PlayerName(int i) => $"プレイヤー{i + 1}";

        public static string BuildStatus(int player) => $"作成フェーズ　{PlayerName(player)} の番";
        public static string SugorokuStatus(int player) => $"すごろくフェーズ　{PlayerName(player)} の番";
        public const string BuildHelp = "手札を選んで、光っている先端につながるように置いてください。";
        public const string SugorokuHelp = "サイコロを振ってください。";
        public const string ChooseBranch = "分岐です。進む道を選んでください（印をクリック）。";
        public static string Choice(int i) => $"道{i + 1}";

        public static string Dice(int n) => $"出目：{n}";
        public static string Drew(int player, CardType t) => $"{PlayerName(player)} は「{t.DisplayName()}」を引きました。";
        public static string TookStar(int player, CardType reward) => $"{PlayerName(player)} が★を取り、「{reward.DisplayName()}」をもらいました！";
        public static string Completed(int player) => $"{PlayerName(player)} の道がゴールまでつながりました！";
        public const string SugorokuStarts = "全員の道ができました。すごろくフェーズを始めます！";
        public static string Goaled(int player) => $"{PlayerName(player)} がゴールしました！";
        public const string CannotPass = "まだ置ける場所があるので、パスできません。";
        public static string Passed(int player) => $"{PlayerName(player)} はパスしました。";

        public const string ResultTitle = "結果";
        public static string Rank(int rank, int player) => $"{rank}位　{PlayerName(player)}";

        public static string Reason(PlaceResult r)
        {
            switch (r)
            {
                case PlaceResult.Ok: return "ここに置けます。";
                case PlaceResult.Overlap: return "他のカードと重なっています。";
                case PlaceResult.NotConnected: return "自分の道の先につながっていません。";
                case PlaceResult.ShiftedWideConnection: return "1本道どうしを半マスずらしてつなぐことはできません。";
                case PlaceResult.WouldTrapSomeone: return "誰かがゴールまで道を作れなくなるので置けません。";
                default: return "";
            }
        }
    }
}
