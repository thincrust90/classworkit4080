using System.Collections.Generic;
using UnityEngine;
using TMPro;


public class ControlSchemeSelector : MonoBehaviour
{
    private TMP_Dropdown dropdown;
    
    private void Start()
    {
        dropdown = GetComponent<TMP_Dropdown>();

        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string>
        {
            ControlSettings.Describe(ControlScheme.WASD),
            ControlSettings.Describe(ControlScheme.ClickToMove)
        });

        dropdown.SetValueWithoutNotify((int)ControlSettings.Load());
        dropdown.onValueChanged.AddListener(OnChanged);
    }
    
    private void OnChanged(int index)
    {
        ControlSettings.Save((ControlScheme)index);
    }
}
