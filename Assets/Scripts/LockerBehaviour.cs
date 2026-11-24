using UnityEngine;

public class LockerBehaviour : MonoBehaviour
{
    [SerializeField] int numToUnlock;

    void Start()
    {
        if (DataManager.Instance.data.mouses < numToUnlock) gameObject.SetActive(true);
        else gameObject.SetActive(false);
    }
}
