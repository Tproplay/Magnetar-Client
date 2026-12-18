using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using System.Linq;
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
    private static readonly Dictionary<string, FieldInfo> BoardTagFieldMap =
        BoardTagFields.ToDictionary(f => f.Name, f => f, StringComparer.Ordinal);

    public StringMultiSelectSetting BoardTagSetting;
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
                BoardTagSetting.AddOption(No_Board_Text, Translate(No_Board_Text));
            }
            else
            {
                BoardTagSetting.SelectedValues.Clear();
                BoardTagSetting.Options.Clear();

                foreach (FieldInfo @field in BoardTagFields)
                {
                    var name = @field.Name;
                    var val = @field.GetValue(value);

                    BoardTagSetting.AddOption(name, name);
                    if (val is bool select)
                    {
                        if (select) BoardTagSetting.SelectedValues.Add(name);
                    }
                }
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
            Options = new Dictionary<string, string>
            {
                {No_Board_Text, No_Board_Text}
            },
            CustomNames = new Dictionary<string, string>
            {
                {No_Board_Text, No_Board_Text}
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
        BoardTagSetting.CustomNames[No_Board_Text] = Translate(No_Board_Text);
        RefreshTagCustomNames();
    }

    private void RefreshTagCustomNames()
    {
        Dictionary<string, string> fieldNames = TranslateStruct<Board.BoardTag>();
        foreach (FieldInfo field in BoardTagFields)
        {
            BoardTagSetting.CustomNames[field.Name] = fieldNames.TryGetValue(field.Name, out var customName) && !string.IsNullOrEmpty(customName)
                ? customName
                : field.Name;
        }
    }


    // Mod Logic

    void ApplyTagChange(string tag, bool enable)
    {
        if (string.IsNullOrEmpty(tag) || !BoardTagFieldMap.TryGetValue(tag, out FieldInfo field) || GameData.BoardInstanceIsNull)
            return;

        var boardTag = GameData.BoardInstance.boardTag;

        object boxedTag = boardTag;

        field.SetValue(boxedTag, enable);
        GameData.BoardInstance.boardTag = (Board.BoardTag)boxedTag;
    }
}
