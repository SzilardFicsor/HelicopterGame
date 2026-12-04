using DG.Tweening;
using UnityEngine;

public class ParticleHandler_Helicopter : MonoBehaviour
{
    [Header("Particles")]
    [SerializeField] private ParticleSystem _dustKickup;
    [SerializeField] private Transform _dustKickupTransform;
    [SerializeField] private float _emissionRateDustKickup = 30;

    [Header("Values")]
    [SerializeField] private float _dustKickupMaxHeight = 10;
    [SerializeField] private Transform _dustKickupEmitterPoint;
    [SerializeField] private float _offsetMultiplier = 0.1f;
    [SerializeField] private LayerMask _layerMask;


    private Rigidbody _aircraftRb;

    private float _absoluteDistanceValue;

    private void Start()
    {
        _aircraftRb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        CheckGroundDistance();
    }
    private void LateUpdate()
    {
        UpdateParticlePosition();
        
    }
    private void UpdateParticlePosition()
    {
        Vector3 localVelocity = _aircraftRb.transform.InverseTransformDirection(_aircraftRb.linearVelocity);

        Vector3 pos = new Vector3(_dustKickupEmitterPoint.localPosition.x, _dustKickupEmitterPoint.localPosition.y, localVelocity.normalized.z * localVelocity.magnitude  * _offsetMultiplier);
        _dustKickupEmitterPoint.localPosition = pos;
    }
    private void CheckGroundDistance()
    {
        RaycastHit hit;
        if (Physics.Raycast(_dustKickupEmitterPoint.position, Vector3.down, out hit, _dustKickupMaxHeight,_layerMask))
        {
            Vector3 position = _dustKickupEmitterPoint.position;
            float distance = hit.distance;
            float value = distance / _dustKickupMaxHeight;
            value = Mathf.Clamp01(value);
            _absoluteDistanceValue = 1 - value;
            position.y = hit.point.y;
            SetKickupDustPos(position);
            SetKickupDust(_absoluteDistanceValue);
        }
    }

    private void SetKickupDustPos(Vector3 position)
    {
        _dustKickupTransform.position = position;
    }
    private void SetKickupDust(float heightValue)
    {
        var rate = _dustKickup.emission;
        rate.rateOverTime = _emissionRateDustKickup * heightValue;
    }


}
