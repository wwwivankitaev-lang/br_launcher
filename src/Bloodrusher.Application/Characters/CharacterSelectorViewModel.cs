using Bloodrusher.Application.Common;
using Bloodrusher.Core.Characters;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bloodrusher.Application.Characters;

/// <summary>
/// Page-scoped selector state. Home and Profile receive separate instances,
/// while both instances operate on the same CharacterService and saved data.
/// </summary>
public sealed partial class CharacterSelectorViewModel : ViewModelBase
{
    private readonly ICharacterService characterService;

    public CharacterSelectorViewModel(ICharacterService characterService)
    {
        this.characterService = characterService ?? throw new ArgumentNullException(nameof(characterService));
    }

    public IReadOnlyList<CharacterProfile> Characters => characterService.Characters;

    public CharacterProfile? ActiveCharacter => characterService.ActiveCharacter;

    [ObservableProperty]
    private bool isDropdownOpen;

    [ObservableProperty]
    private bool showCreateCharacterPanel;

    [ObservableProperty]
    private string? openCharacterMenuId;

    [ObservableProperty]
    private string? confirmingDeleteCharacterId;

    [ObservableProperty]
    private bool deleteCharacterConfirmed;

    [ObservableProperty]
    private string? characterFormError;

    [ObservableProperty]
    private string newCharacterNameDraft = string.Empty;

    public CharacterOperationResult SelectCharacter(string id)
        => characterService.Select(id);

    public CharacterOperationResult CreateCharacter(string name)
        => characterService.Create(name);

    public CharacterOperationResult DeleteCharacter(string id)
        => characterService.Delete(id);

    /// <summary>
    /// Close transient UI state when its owning page leaves navigation.
    /// The shared character selection and persisted data are not changed.
    /// </summary>
    public void ResetForNavigation()
    {
        IsDropdownOpen = false;
        ShowCreateCharacterPanel = false;
        OpenCharacterMenuId = null;
        ConfirmingDeleteCharacterId = null;
        DeleteCharacterConfirmed = false;
        CharacterFormError = null;
        NewCharacterNameDraft = string.Empty;
        ClearError();
    }
}
