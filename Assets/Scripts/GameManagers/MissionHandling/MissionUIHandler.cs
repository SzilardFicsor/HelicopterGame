using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public class MissionUIHandler : MonoBehaviour
{
    [Header("Elimination")]
    [SerializeField] private GameObject _eliminationMessage;
    [SerializeField] private TextMeshProUGUI _eliminationText;
    [Header("Destroy Infrastructure")]
    [SerializeField] private GameObject _infrastructureMessage;
    [SerializeField] private TextMeshProUGUI _infrastructureText;

    //Variables
    private Sequence _popupSequence;
    private Queue<MissionObjective> _popupQueue = new Queue<MissionObjective>();
    private bool _isShowingPopup;
    private void OnEnable()
    {
    }
    private void Start()
    {
        MissionEventsHandler.Instance.OnObjectiveFinished += HandleObjectiveFinished;
        
    }
    private void OnDisable()
    {
        MissionEventsHandler.Instance.OnObjectiveFinished -= HandleObjectiveFinished;
        _popupSequence?.Kill();
        _popupQueue.Clear();
        _isShowingPopup = false;
    }

    private void HandleObjectiveFinished(MissionObjective obj)
    {

        QueuePopup(obj);
    }
    private void QueuePopup(MissionObjective obj)
    {
        _popupQueue.Enqueue(obj);
        if(!_isShowingPopup)
        {
            ShowNextPopup();
        }
    }
    private void ShowNextPopup()
    {
        if (_popupQueue.Count == 0)
        {
            _isShowingPopup = false;
            return;
        }
        _isShowingPopup = true;
        MissionObjective obj = _popupQueue.Dequeue();
        switch (obj.ObjectiveType)
        {
            case ObjectiveType.TargetElimination:
                UIElimination(obj.CashReward);
                break;
            case ObjectiveType.DestroyInfrastructure:
                UIInfrastructure(obj.CashReward);
                break;
            default:
                break;

        }
    }

    private void UIElimination(float cashReward)
    {
        _eliminationMessage.SetActive(true);
        _eliminationText.text = cashReward.ToString();
        DoScalePopup(_eliminationMessage.transform, 1, 0.6f, 3);
    }
    private void UIInfrastructure(float cashReward)
    {
        _infrastructureMessage.SetActive(true);
        _infrastructureText.text = cashReward.ToString();
        DoScalePopup(_infrastructureMessage.transform, 1, 0.6f, 3);
    }

    private void DoScalePopup(Transform transform, float toScale, float animationTime = 1f,float showTime =3f, Ease easing = Ease.OutExpo)
    {
        transform.localScale = Vector3.zero;
        _popupSequence?.Kill();
        _popupSequence = DOTween.Sequence();
        _popupSequence.Append(
            transform.DOScale(toScale, animationTime)
                .SetEase(easing).SetUpdate(true)
        );
        _popupSequence.AppendInterval(showTime);
        _popupSequence.Append(
            transform.DOScale(Vector3.zero, animationTime)
                .SetEase(easing)
        );
        _popupSequence.OnComplete(() =>
        {
            transform.gameObject.SetActive(false);
            _isShowingPopup = false;
            ShowNextPopup();
        });
    }
}
