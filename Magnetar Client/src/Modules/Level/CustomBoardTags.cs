using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using System.Reflection;
using Magnetar_Client.Utils;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;


public class CustomBoardTags : Module
{
    // Mod Info
    public override string Name { get; set; } = "Custom Board Tags";
    public override string Description { get; set; } = "Allows you to modify the BoardTag of the current level.";
    public override string SearchHints { get; set; } = "customboardtags boardtag boardtagger boardtagmod " +
        "leveltags boardtageditor boardtagmodifier customtags leveltagger boardtagchanger tagmanager " +
        "tageditor leveltagmod tagmodifier boardproperties tagoverride boardconfig levelproperties tagselector " +
        "boardtagsettings boardtagcheat";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod Data

    bool _active;
    public override bool Active 
    { 
        get => _active;
        set
        {
            _active = value;
            BoardTagSetting.IsDisabled = !value;
        }
    }

    public static CustomBoardTags instance;

    private static readonly FieldInfo[] BoardTagFields = typeof(Board.BoardTag).GetFields();

    public MultiSelectSetting BoardTagSetting;
    Board.BoardTag? _originalTag;
    public Board.BoardTag? OriginalTags
    {
        get => _originalTag;
        set
        {
            _originalTag = value;
            if (value == null)
            {
                BoardTagSetting.SelectedValues.Clear();
                BoardTagSetting.Options.Clear();
                BoardTagSetting.AddOption(-1, Translate(No_Board_Text));
            }
            else
            {
                BoardTagSetting.SelectedValues.Clear();
                BoardTagSetting.Options.Clear();

                int i = 0;
                foreach (FieldInfo @field in BoardTagFields)
                {
                    var name = @field.Name;
                    var val = @field.GetValue(value);

                    BoardTagSetting.AddOption(i, name);
                    if (val is bool select)
                    {
                        if (select) BoardTagSetting.SelectedValues.Add(i);
                    }
                    i++;
                }

                RefreshTagCustomNames();
            }
        }
    }

    const string No_Board_Text = "No Board Instance is active!";

    public CustomBoardTags() 
    { 
        instance = this;

        RegisterTranslations(Translator.CreateDictionary(new string[]
        {
            No_Board_Text,
        }));

        CreateCategory("General");

        BoardTagSetting = new("Tags")
        {
            Options = new System.Collections.Generic.Dictionary<int, string>
            {
                {-1, No_Board_Text}
            },
            CustomNames = new System.Collections.Generic.Dictionary<int, string>
            {
                {-1, No_Board_Text}
            },
            OnSelectionChanged = ApplyTagChange,
            Tooltip = "Displays the tags of the current Level, click on any tag to activate/deactive it."
        };

        AddSettings(BoardTagSetting);
        EndCategory();

        RefreshTagCustomNames();

        GameData.Actions.OnBoardInstantiated += (board) =>
        {
            OriginalTags = board.boardTag;
            BoardTagSetting.IsDisabled = false;
        };

        GameData.Actions.OnBoardDestroyed += () =>
        {
            OriginalTags = null;
            BoardTagSetting.IsDisabled = true;
        };

        GameData.Actions.OnBoardDied += () =>
        {
            OriginalTags = null;
            BoardTagSetting.IsDisabled = true;
        };
    }

    public override void OnLanguageChanged()
    {
        BoardTagSetting.CustomNames[-1] = Translate(No_Board_Text);
        RefreshTagCustomNames();
    }

    private void RefreshTagCustomNames()
    {
        Dictionary<string, string> fieldNames = TranslateStruct<Board.BoardTag>();
        for (int i = 0; i < BoardTagFields.Length; i++)
        {
            string fieldName = BoardTagFields[i].Name;
            BoardTagSetting.CustomNames[i] = fieldNames.TryGetValue(fieldName, out var customName) && !string.IsNullOrEmpty(customName)
                ? customName
                : fieldName;
        }
    }


    // Mod Logic

    void ApplyTagChange(int tag, bool enable)
    {
        if (tag < 0 || tag >= BoardTagFields.Length || GameData.BoardInstanceIsNull) return;

        var boardTag = GameData.BoardInstance.boardTag;

        object boxedTag = boardTag;

        BoardTagFields[tag].SetValue(boxedTag, enable);
        GameData.BoardInstance.boardTag = (Board.BoardTag)boxedTag;
    }
}
