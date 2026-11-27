using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class PlayerCountSelector : MonoBehaviour
{
    [Header("Buttons")]
    public Button player1Button;
    public Button player2Button;
    public Button player3Button;
    public Button player4Button;

    [Header("Navigation")]
    public Button startButton; // drag StartButton here

    [Header("Selected / Deselected Colors")]
    public Color selectedColor = new Color(1f, 0.8f, 0f);
    public Color deselectedColor = new Color(0.3f, 0.3f, 0.3f);

    private int _selectedCount = 2;
    private Button[] _buttons;
    private Button _lastSelectedPlayerButton;

    void Start()
    {
        _buttons = new Button[] { player1Button, player2Button, player3Button, player4Button };

        player1Button.onClick.AddListener(() => { SelectCount(1); SetLastSelected(player1Button); });
        player2Button.onClick.AddListener(() => { SelectCount(2); SetLastSelected(player2Button); });
        player3Button.onClick.AddListener(() => { SelectCount(3); SetLastSelected(player3Button); });
        player4Button.onClick.AddListener(() => { SelectCount(4); SetLastSelected(player4Button); });

        SelectCount(2);
        SetLastSelected(player2Button);

        EventSystem.current.SetSelectedGameObject(player2Button.gameObject);
    }

    void SetLastSelected(Button btn)
    {
        _lastSelectedPlayerButton = btn;

        // Update StartButton's "up" navigation to point to last selected
        if (startButton != null)
        {
            Navigation nav = startButton.navigation;
            nav.selectOnUp = _lastSelectedPlayerButton;
            startButton.navigation = nav;
        }
    }

    void SelectCount(int count)
    {
        _selectedCount = count;
        PlayerPrefs.SetInt("PlayerCount", count);
        PlayerPrefs.Save();

        for (int i = 0; i < _buttons.Length; i++)
        {
            Color c = (i < count) ? selectedColor : deselectedColor;
            _buttons[i].GetComponent<Image>().color = c;
        }

        Debug.Log("Player count set to: " + count);
    }

    void Update()
    {
        // Track whichever player button is currently focused by controller
        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current == null) return;

        Button focused = current.GetComponent<Button>();
        if (focused == null) return;

        // Only track if it's one of our player buttons
        foreach (Button b in _buttons)
        {
            if (focused == b)
            {
                // Update StartButton's up navigation dynamically
                Navigation nav = startButton.navigation;
                nav.selectOnUp = focused;
                startButton.navigation = nav;
                break;
            }
        }
    }
}