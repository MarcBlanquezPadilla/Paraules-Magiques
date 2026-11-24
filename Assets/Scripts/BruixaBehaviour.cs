using UnityEngine;

public class BruixaBehaviour : MonoBehaviour
{
    private Animator _animator;

    void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
    }

    public void BruixaSad()
    {
        _animator.SetTrigger("cry");
    }
    public void BruixaHappy()
    {
        _animator.SetTrigger("happy");
    }
}
