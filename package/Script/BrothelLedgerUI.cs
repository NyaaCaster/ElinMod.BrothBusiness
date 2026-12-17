using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal static class BrothelLedgerUI
{
    private static readonly BrothelText Title = new("风俗营业记录", "Brothel Business Ledger", "風俗営業記録");
    private static readonly BrothelText Members = new("成员一览", "Members", "メンバー一覧");
    private static readonly BrothelText Territory = new("所属领地", "Home Territory", "所属領地");
    private static readonly BrothelText MemberInfo = new("成员信息", "Member Details", "メンバー情報");
    private static readonly BrothelText Total = new("总接客次数", "Total Visits", "総接客回数");
    private static readonly BrothelText Popularity = new("人气值", "Popularity", "人気");
    private static readonly BrothelText Rank = new("段位", "Rank", "ランク");
    private static readonly BrothelText Visits = new("接客次数", "Visits", "接客回数");
    private static readonly BrothelText PersonalPopularity = new("累计人气", "Popularity Earned", "累計人気");
    private static readonly BrothelText Services = new("服务次数", "Service Counts", "サービス回数");
    private static readonly BrothelText Development = new("开发度", "Development", "開発度");
    private static readonly BrothelText Empty = new("暂无记录", "No records yet", "記録なし");
    private static readonly BrothelText[] Parts =
    {
        new("口", "Mouth", "口"), new("胸", "Chest", "胸"),
        new("股", "Crotch", "股"), new("尻", "Buttocks", "尻")
    };

    internal static void Open()
    {
        Chara[] workers = EClass.game.cards.globalCharas.Values
            .Where(worker => BrothelBusinessRules.GetCurrentPlayerBranch(worker) != null
                && !worker.IsPC && BrothelBusinessStatistics.TotalServices(worker) > 0)
            .GroupBy(worker => worker.uid).Select(group => group.First())
            .OrderBy(LandName, StringComparer.CurrentCulture)
            .ThenBy(worker => worker.Name, StringComparer.CurrentCulture)
            .ThenBy(worker => worker.uid).ToArray();

        LayerPeople layer = LayerPeople.Create(LayerPeople.Mode.Party);
        layer.idLayer = "BrothelBusinessLedger";
        layer.search.gameObject.SetActive(false);
        layer.search = null;

        LayerQuestBoard ranking = Resources.Load<LayerQuestBoard>("UI/Layer/LayerQuestBoard");
        if (!ranking || !ranking.listRanking)
        {
            ranking = Resources.LoadAll<LayerQuestBoard>("UI").First(board => board.listRanking);
        }
        UIText rankText = ranking.listRanking.moldItem.GetComponentInChildren<ButtonChara>(true).textAlias;
        var mini = Resources.Load<LayerInventory>("UI/Layer/LayerInventory/LayerInventoryGrid").mini;
        var details = new DetailsList(mini, rankText, ranking.gradientRank, workers.FirstOrDefault());
        layer.multi.AddOwner(0, new MemberList(workers, details));
        layer.multi.AddOwner(1, details);
        EClass.ui.AddLayer(layer);

        Window left = layer.multi.windows[0];
        left.SetCaption(Title.Value);
        AddBusinessHeader(left, mini, rankText, ranking.gradientRank);
        details.Show(details.Selected);
        layer.RebuildLayout(recursive: true);
    }

    private static string LandName(Chara worker) => worker.homeZone?.Name ?? worker.currentZone?.Name ?? "???";

    private static void AddBusinessHeader(Window left, WindowCharaMini mini, UIText rankText, Gradient colors)
    {
        // The party list already leaves 60 units above its viewport for column headings.
        RectTransform header = NewRect("Business summary", left.transform);
        header.SetSiblingIndex(left.view.transform.GetSiblingIndex());
        LayoutElement size = header.gameObject.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = 52;
        size.flexibleHeight = 0;

        int popularity = BrothelBusinessStatistics.TotalBusinessPopularity;
        AddText(mini.textInfo1, header, Total.Value, 14, 31, 100, 31, FontColor.Topic);
        AddText(mini.textName, header, BrothelBusinessStatistics.TotalBusinessServices.ToString("N0"), 116, 31, 123, 31);
        AddText(mini.textInfo1, header, Popularity.Value, 246, 31, 87, 31, FontColor.Topic);
        AddText(mini.textName, header, popularity.ToString("N0"), 336, 31, 119, 31);
        AddText(mini.textInfo1, header, Rank.Value, 460, 31, 54, 31, FontColor.Topic);
        SetRank(AddText(rankText, header, "", 514, 30, 34, 32), colors, BrothelBusinessStatistics.GetBusinessRank(popularity));
        AddHeader(mini, header, Members.Value, 10, 70);
        AddHeader(mini, header, Territory.Value, 290, 70);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Place(RectTransform rect, float x, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -top);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void AddHeader(WindowCharaMini mini, Transform parent, string title, float x, float top)
    {
        UIHeader header = UnityEngine.Object.Instantiate(mini.moldHeader, parent, false);
        header.gameObject.SetActive(true);
        Place((RectTransform)header.transform, x, top, 0, 32);
        header.SetText(title);
    }

    internal static void FitLine(UIText text)
    {
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextMaxSize = text.fontSize;
        text.resizeTextMinSize = 10;
        text.resizeTextForBestFit = true;
    }

    private static UIText AddText(UIText source, Transform parent, string value, float x, float top,
        float width, float height, FontColor color = FontColor.DontChange)
    {
        UIText text = UnityEngine.Object.Instantiate(source, parent, false);
        text.gameObject.SetActive(true);
        var fitter = text.GetComponent<ContentSizeFitter>();
        if (fitter)
        {
            fitter.enabled = false;
        }
        text.raycastTarget = false;
        text.alignment = TextAnchor.MiddleLeft;
        text.SetText(value, color);
        Place(text.rectTransform, x, top, width, height);
        FitLine(text);
        return text;
    }

    private static void SetRank(UIText text, Gradient colors, int rank)
    {
        text.alignment = TextAnchor.MiddleCenter;
        text.SetText(TraitChara.ListRank[rank]);
        text.color = colors.Evaluate(rank * 0.1f);
    }

    private sealed class MemberList : BaseListPeople
    {
        private readonly Chara[] workers;
        private readonly DetailsList details;

        internal MemberList(Chara[] workers, DetailsList details)
        {
            this.workers = workers;
            this.details = details;
        }

        public override string TextHeader => Members.Value;
        public override string IdHeaderRow => null;
        public override bool IsDisabled(Chara c) => false;

        public override void List()
        {
            list.useHighlight = false;
            list.callbacks = new UIList.Callback<Chara, ItemGeneral>
            {
                onList = _ =>
                {
                    foreach (Chara worker in workers)
                    {
                        list.Add(worker);
                    }
                },
                onRedraw = (worker, item, _) =>
                {
                    item.SetChara(worker, this);
                    item.button1.mainText.SetText(worker.Name, FontColor.ButtonGeneral);
                    item.SetSubText(LandName(worker), 320);
                    FitLine(item.button1.mainText);
                    FitLine(item.button1.subText);
                    item.Build();
                },
                onClick = (worker, _) => details.Show(worker)
            };
            list.List(UIList.SortMode.ByNone);
            if (details.Selected != null)
            {
                list.Select(details.Selected);
            }
        }

        public override void OnRefreshMenu()
        {
        }
    }

    private sealed class DetailsList : ListOwner
    {
        private readonly WindowCharaMini mini;
        private readonly UIText rankText;
        private readonly Gradient colors;
        private readonly UIText[] serviceCounts = new UIText[BrothelServices.All.Count];
        private readonly UIText[] values = new UIText[Parts.Length];
        private readonly UIText[] ranks = new UIText[Parts.Length];
        private UIText name;
        private UIText visits;
        private UIText popularity;

        internal DetailsList(WindowCharaMini mini, UIText rankText, Gradient colors, Chara selected)
        {
            this.mini = mini;
            this.rankText = rankText;
            this.colors = colors;
            Selected = selected;
        }

        internal Chara Selected { get; private set; }
        public override string TextHeader => MemberInfo.Value;

        public override void List()
        {
            if (name)
            {
                return;
            }

            // Keep the party window as the list owner, with the exchange sheet as its only visible surface.
            window.imageBG.gameObject.SetActive(false);
            window.rectCaption.gameObject.SetActive(false);
            window.rectCorner.gameObject.SetActive(false);
            window.view.gameObject.SetActive(false);
            RectTransform sheet = NewRect("Member details", window.transform);
            sheet.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            sheet.anchorMin = Vector2.zero;
            sheet.anchorMax = Vector2.one;
            sheet.offsetMin = sheet.offsetMax = Vector2.zero;
            var paper = sheet.gameObject.AddComponent<Image>();
            Image original = mini.GetComponent<Window>().imageBG;
            paper.sprite = original.sprite;
            paper.type = original.type;
            sheet.gameObject.AddComponent<Shadow>();

            name = AddText(mini.textName, sheet, Empty.Value, 76, 16, 276, 32);
            if (Selected == null)
            {
                return;
            }

            visits = AddSummary(sheet, Visits.Value, 48);
            popularity = AddSummary(sheet, PersonalPopularity.Value, 74);
            AddHeader(mini, sheet, Services.Value, 34, 108);
            RectTransform services = AddTable(sheet, "Service counts", 144, serviceCounts.Length);
            for (int i = 0; i < serviceCounts.Length; i++)
            {
                serviceCounts[i] = AddRow(services, BrothelServices.All[i].Name.Value, i);
            }

            AddHeader(mini, sheet, Development.Value, 34, 376);
            RectTransform development = AddTable(sheet, "Development", 412, Parts.Length);
            for (int i = 0; i < Parts.Length; i++)
            {
                values[i] = AddRow(development, Parts[i].Value, i);
                ranks[i] = AddText(rankText, development, "", 264, i * RowHeight, 38, RowHeight);
            }
        }

        private const int RowHeight = 31;

        private UIText AddSummary(Transform sheet, string label, int top)
        {
            AddText(mini.textInfo1, sheet, label, 76, top, 140, 26, FontColor.Topic);
            return AddText(mini.textInfo1, sheet, "", 222, top, 128, 26);
        }

        private RectTransform AddTable(Transform sheet, string title, int top, int count)
        {
            RectTransform table = NewRect(title, sheet);
            Place(table, 34, top, 318, RowHeight * count);
            var mold = Resources.Load<RawImage>("UI/Element/List/BGList dot");
            var dots = UnityEngine.Object.Instantiate(mold, table, false);
            dots.raycastTarget = false;
            dots.uvRect = new Rect(0, 0, table.rect.width / dots.texture.width * mini.moldListResist.bgUvFix.x, count);
            return table;
        }

        private UIText AddRow(Transform table, string label, int index)
        {
            int top = index * RowHeight;
            AddText(mini.textInfo1, table, label, 18, top, 130, RowHeight);
            UIText value = AddText(mini.textInfo1, table, "", 150, top, 104, RowHeight);
            value.alignment = TextAnchor.MiddleRight;
            return value;
        }

        public override void OnRefreshMenu()
        {
            window.menuLeft.Clear();
            window.menuRight.Clear();
        }

        internal void Show(Chara worker)
        {
            Selected = worker;
            List();
            if (worker == null)
            {
                return;
            }

            name.SetText(worker.Name);
            visits.SetText(BrothelBusinessStatistics.TotalServices(worker).ToString("N0"));
            popularity.SetText(BrothelBusinessStatistics.Popularity(worker).ToString("N0"));
            for (int i = 0; i < serviceCounts.Length; i++)
            {
                serviceCounts[i].SetText(BrothelBusinessStatistics.ServiceCount(worker, BrothelServices.All[i]).ToString("N0"));
            }
            for (int i = 0; i < Parts.Length; i++)
            {
                int value = worker.GetInt(BrothelBusinessStatistics.BodyKeys[i]);
                values[i].SetText(value.ToString("N0"));
                SetRank(ranks[i], colors, BrothelBusinessStatistics.GetDevelopmentRank(value));
            }
        }
    }
}
