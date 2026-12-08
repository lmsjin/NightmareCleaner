using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아트 파티클 프리팹을 한 번 재생하고, 가장 긴 파티클이 끝나면 꺼서 풀에 돌려놓는다(NCFx가 만든다).
/// 회전·크기는 프리팹 그대로 두고 위치만 옮긴다.
/// </summary>
public class NCFxOneShot : MonoBehaviour
{
    private ParticleSystem[] _systems;
    private Stack<NCFxOneShot> _pool;
    private float _length;
    private float _until;

    public void Init(Stack<NCFxOneShot> pool)
    {
        _pool = pool;
        _systems = GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem system in _systems)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            _length = Mathf.Max(_length, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
        }
    }

    public void Play(Vector3 position)
    {
        transform.position = position;
        foreach (ParticleSystem system in _systems)
        {
            system.Clear(false);
            system.Play(false);
        }

        _until = Time.time + _length;
    }

    private void Update()
    {
        if (Time.time < _until)
        {
            return;
        }

        gameObject.SetActive(false);
        _pool?.Push(this);
    }
}
