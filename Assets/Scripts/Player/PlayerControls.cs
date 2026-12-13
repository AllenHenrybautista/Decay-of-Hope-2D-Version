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
        _isSprinting = _sprintRequested && Movement != Vector2.zero;
        float speed = _isSprinting ? _speed * _sprintMultiplier : _speed;
        _rb.velocity = Movement * speed;
        _playerStats.UpdateStamina(_isSprinting, Time.deltaTime);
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
        if (footstepSFX == null)
            return;
        
        if (Movement != Vector2.zero && Time.time >= nextFootstepTime)
        {
            footstepSFX.Play();
            nextFootstepTime = Time.time + (_isSprinting ? footstepInterval / 1.5f : footstepInterval);
        }
    }
}
