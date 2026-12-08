using UnityEngine;
using UnityEngine.Events;


[CreateAssetMenu(menuName = "Event/VoidEventSo")]
public class VoidEventSo : ScriptableObject
{
    public UnityAction OnEventRaised;

    public void RaiseEvent()
    {
        OnEventRaised?.Invoke();
    }
}