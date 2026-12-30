using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerControls : MonoBehaviour
{
    [SerializeField] private float _speed = 5f;
    [SerializeField] private float _sprintMultiplier = 1.5f;

    [SerializeField, Range(0f, 1f)] private float exhaustedSpeedMultiplier = 0.7f;

    //Input System
    private bool _sprintRequested;
    private Rigidbody2D _rb;
    private Animator _animator;
    private InputAction _moveAction;
    private PlayerInput _playerInput;
    private PlayerCombat _playerCombat;
    private InputAction _sprintAction;
    private bool _isSprinting = false;

    private PlayerStats _playerStats;

    //Animation Parameters
    private const string Horizontal = "Horizontal";
    private const string Vertical = "Vertical";
    private const string LastHorizontal = "LastHorizontal";
    private const string LastVertical = "LastVertical";


    public static Vector2 Movement;
    public static event System.Action<Vector2, float> Noise;
    public static void ReportNoise(Vector2 position, float radius) => Noise?.Invoke(position, radius);
    public AudioSource footstepSFX;
    public float footstepInterval = 0.5f;
    private float nextFootstepTime;

    private void Awake()
    {
        SetupPlayer();
        ReadInputs();
    }

    private void Update()
    {
        PlayerMove();
        HandleAnimation();
        PlayFootstepSound();
    }

    private void SetupPlayer()
    {
        _rb = GetComponent<Rigidbody2D>();
        _animator = GetComponent<Animator>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerStats = GetComponent<PlayerStats>();
    }

    private void ReadInputs()
    {
        _playerInput = GetComponent<PlayerInput>();
        if (_playerInput != null)
        {
            _moveAction = _playerInput.actions["Move"];
            _sprintAction = _playerInput.actions["Sprint"];
            _sprintAction.started += ctx => _sprintRequested = true;
            _sprintAction.canceled += ctx => _sprintRequested = false;
        }
                
        else
            Debug.LogError("PlayerInput is Missing");
    }

    private void PlayerMove()
    {
        if (_moveAction != null)
            Movement = _moveAction.ReadValue<Vector2>();

        // Exhaustion requires releasing and pressing sprint again.
        if (!_playerStats.CanSprint) _sprintRequested = false;
        _isSprinting = !_playerCombat.IsAttacking && _sprintRequested && Movement != Vector2.zero;
        _playerStats.UpdateStamina(_isSprinting, Movement != Vector2.zero, _playerCombat.IsAttacking, Time.deltaTime);
        if (_playerStats.IsExhausted)
        {
            _sprintRequested = false;
            _isSprinting = false;
        }

        float speed = _isSprinting ? _speed * _sprintMultiplier : _speed;
        float limit = _playerStats.IsExhausted ? exhaustedSpeedMultiplier : 1f;
        _rb.velocity = Movement * speed * Mathf.Min(limit, _playerCombat.MovementMultiplier);
    }

    private void Pickup()
    {
        _moveAction = _playerInput.actions["pickup"];
    }

    private void HandleAnimation()
    {
        // Four-direction sprites use horizontal facing on exact diagonals.
        Vector2 facing = Mathf.Abs(Movement.x) >= Mathf.Abs(Movement.y)
            ? new Vector2(Movement.x, 0f).normalized
            : new Vector2(0f, Movement.y).normalized;
        _animator.SetFloat(Horizontal, facing.x);
        _animator.SetFloat(Vertical, facing.y);

        if (facing != Vector2.zero)
        {
            _animator.SetFloat(LastHorizontal, facing.x);
            _animator.SetFloat(LastVertical, facing.y);
        }

        _playerCombat.UpdateDirection(
            _animator.GetFloat(LastHorizontal),
            _animator.GetFloat(LastVertical)
        );
    }

    private void PlayFootstepSound()
    {
        if (Time.timeScale <= 0f)
            return;
        
        if (Movement != Vector2.zero && Time.time >= nextFootstepTime)
        {
            ReportNoise(_rb.worldCenterOfMass, _isSprinting ? 5f : 2f);
            if (footstepSFX) footstepSFX.Play();
            nextFootstepTime = Time.time + (_isSprinting ? footstepInterval / 1.5f : footstepInterval);
        }
    }
}
