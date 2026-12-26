using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;
using DebtSight;

public class LoanUIController : MonoBehaviour
{
    [Header("DebtSight Connection")]
    public DebtSightBridge bridge;

    [Header("Optional External API (FastAPI / Flask)")]
    public bool useExternalApi = false;
    public string apiBaseUrl = "http://127.0.0.1:8000";

    [Header("Input Controls")]
    public TMP_InputField amountInput;
    public TMP_InputField rateInput;
    public TMP_Dropdown periodDropdown;
    public Slider tenureSlider;
    public TextMeshProUGUI tenureValueText;

    [Header("Lender Toggles")]
    public Toggle bankMUDRAToggle;
    public Toggle shgToggle;
    public Toggle informalToggle;

    [Header("Income Toggles")]
    public Toggle incomeBelow10k;
    public Toggle income10kTo25k;
    public Toggle income25kTo50k;
    public Toggle incomeAbove50k;

    [Header("Home Dashboard Dynamic Displays")]
    public TextMeshProUGUI homeOutstandingDebtText;
    public TextMeshProUGUI homeRepaidText;
    public TextMeshProUGUI homeProgressPercentText;
    public Slider homeProgressSlider;

    [Header("Language Localization (0=EN, 1=KN, 2=HI)")]
    public TMP_Dropdown languageDropdown;
    public int currentLanguage = 0;
    public TextMeshProUGUI langButtonText;
    public TextMeshProUGUI welcomeText;
    public TextMeshProUGUI welcomeSubText;
    public TextMeshProUGUI debtLabelText;
    public TextMeshProUGUI repaidLabelText;
    public TextMeshProUGUI progressLabelText;
    public TextMeshProUGUI alertButtonText;
    public TextMeshProUGUI btnCropsText;
    public TextMeshProUGUI btnLoansText;
    public TextMeshProUGUI btnRiskCheckText;
    public TextMeshProUGUI btnScheduleText;
    public TextMeshProUGUI btnInsightsText;
    public TextMeshProUGUI btnSchemesText;
    public TextMeshProUGUI navHomeText;
    public TextMeshProUGUI navLoansText;
    public TextMeshProUGUI navInsightsText;
    public TextMeshProUGUI navProfileText;

    [Header("Output Displays")]
    public TextMeshProUGUI emiText;
    public TextMeshProUGUI interestText;
    public TextMeshProUGUI riskText;
    public TextMeshProUGUI savingsText;
    public Slider timelineSlider;
    public TextMeshProUGUI timelineMonthText;

    [Header("Screen Panels")]
    public GameObject homeDashboardPanel;
    public GameObject loanInputPanel;
    public GameObject resultsOverlayPanel;
    public GameObject arViewPanel;
    public GameObject featureDetailPanel;

    [Header("Feature Detail Displays")]
    public TextMeshProUGUI detailTitleText;
    public TextMeshProUGUI detailBodyText;

    [Header("3D Visualizer Object")]
    public GameObject visualizerObject;

    private int _currentMonthIndex = -1;
    private string _apiCropSummary;
    private string _apiSchemesSummary;

    private const string KeyHasSaved = "DS_HasSavedState";
    private const string KeyLang = "DS_Language";
    private const string KeyPrincipal = "DS_Principal";
    private const string KeyRate = "DS_Rate";
    private const string KeyPeriod = "DS_RatePeriod";
    private const string KeyTenure = "DS_Tenure";
    private const string KeyMethod = "DS_InterestMethod";
    private const string KeyLender = "DS_LenderType";
    private const string KeyIncome = "DS_IncomeBracket";
    private const string KeyMonthIdx = "DS_MonthIndex";

    [Serializable]
    private class ApiDashboardResponse
    {
        public float outstanding_debt;
        public float repaid_amount;
        public float repayment_progress;
        public string crop_summary;
        public string schemes_summary;
    }

    // --------------------------------------------------
    // INITIALIZATION & OFFLINE STATE RESTORE
    // --------------------------------------------------

    private void Awake()
    {
        if (bridge == null)
        {
            bridge = FindFirstObjectByType<DebtSightBridge>();
            if (bridge == null)
            {
                #pragma warning disable CS0618
                bridge = FindObjectOfType<DebtSightBridge>();
                #pragma warning restore CS0618
            }
        }

        if (visualizerObject == null)
        {
            var vis = FindFirstObjectByType<DebtVisualizerReference>();
            if (vis != null)
            {
                visualizerObject = vis.gameObject;
            }
            else
            {
                var go = GameObject.Find("DebtVisualizer");
                if (go != null) visualizerObject = go;
            }
        }
    }

    private void Start()
    {
        LoadOfflineState();
        ApplyLanguage();

        if (languageDropdown != null)
        {
            languageDropdown.SetValueWithoutNotify(currentLanguage);
            languageDropdown.onValueChanged.AddListener(OnLanguageChanged);
        }

        if (homeDashboardPanel != null)
            ShowHomeScreen();
        else
            ShowLoanInputScreen();

        if (tenureSlider != null)
        {
            UpdateTenureLabel(tenureSlider.value);
            tenureSlider.onValueChanged.AddListener(UpdateTenureLabel);
        }

        if (timelineSlider != null)
        {
            timelineSlider.onValueChanged.AddListener(OnTimelineSliderChanged);
        }

        UpdateHomeDashboard(_currentMonthIndex);
        if (useExternalApi && !string.IsNullOrEmpty(apiBaseUrl))
        {
            StartCoroutine(FetchDashboardFromApi());
        }
    }

    private void OnDestroy()
    {
        if (languageDropdown != null)
            languageDropdown.onValueChanged.RemoveListener(OnLanguageChanged);

        if (tenureSlider != null)
            tenureSlider.onValueChanged.RemoveListener(UpdateTenureLabel);

        if (timelineSlider != null)
            timelineSlider.onValueChanged.RemoveListener(OnTimelineSliderChanged);
    }

    private void SaveOfflineState()
    {
        PlayerPrefs.SetInt(KeyLang, currentLanguage);

        if (bridge != null && bridge.currentInput != null)
        {
            PlayerPrefs.SetInt(KeyHasSaved, 1);
            PlayerPrefs.SetFloat(KeyPrincipal, bridge.currentInput.principal);
            PlayerPrefs.SetFloat(KeyRate, bridge.currentInput.interestRate);
            PlayerPrefs.SetInt(KeyPeriod, (int)bridge.currentInput.ratePeriod);
            PlayerPrefs.SetInt(KeyTenure, bridge.currentInput.tenureMonths);
            PlayerPrefs.SetInt(KeyMethod, (int)bridge.currentInput.interestMethod);
            PlayerPrefs.SetInt(KeyLender, bridge.lenderType);
            PlayerPrefs.SetInt(KeyIncome, bridge.incomeBracket);
            PlayerPrefs.SetInt(KeyMonthIdx, _currentMonthIndex);
        }

        PlayerPrefs.Save();
    }

    private void LoadOfflineState()
    {
        if (PlayerPrefs.HasKey(KeyLang))
            currentLanguage = Mathf.Clamp(PlayerPrefs.GetInt(KeyLang, 0), 0, 2);

        if (bridge == null || PlayerPrefs.GetInt(KeyHasSaved, 0) != 1)
            return;

        bridge.currentInput.principal = Mathf.Max(1f, PlayerPrefs.GetFloat(KeyPrincipal, 50000f));
        bridge.currentInput.interestRate = Mathf.Max(0f, PlayerPrefs.GetFloat(KeyRate, 3f));
        bridge.currentInput.ratePeriod = (RatePeriod)PlayerPrefs.GetInt(KeyPeriod, (int)RatePeriod.Monthly);
        bridge.currentInput.tenureMonths = Mathf.Max(1, PlayerPrefs.GetInt(KeyTenure, 12));
        bridge.currentInput.interestMethod = (InterestMethod)PlayerPrefs.GetInt(KeyMethod, (int)InterestMethod.FlatRate);
        bridge.lenderType = PlayerPrefs.GetInt(KeyLender, 2);
        bridge.incomeBracket = PlayerPrefs.GetInt(KeyIncome, 1);
        _currentMonthIndex = PlayerPrefs.GetInt(KeyMonthIdx, -1);

        bridge.Recalculate();

        if (_currentMonthIndex >= 0 && bridge.currentSchedule != null &&
            bridge.currentSchedule.monthlyBalance != null &&
            _currentMonthIndex < bridge.currentSchedule.monthlyBalance.Count)
        {
            bridge.ScrubTimeline(_currentMonthIndex);
        }
    }

    // --------------------------------------------------
    // DYNAMIC HOME DASHBOARD & OPTIONAL EXTERNAL API
    // --------------------------------------------------

    public void UpdateHomeDashboard(int monthIndex = -1)
    {
        if (bridge == null || bridge.currentSchedule == null ||
            bridge.currentSchedule.monthlyBalance == null ||
            bridge.currentSchedule.monthlyBalance.Count == 0)
        {
            return;
        }

        _currentMonthIndex = monthIndex;

        float principal = bridge.currentInput.principal;
        float outstanding = (monthIndex >= 0 && monthIndex < bridge.currentSchedule.monthlyBalance.Count)
            ? bridge.currentSchedule.monthlyBalance[monthIndex]
            : principal;

        float repaid = Mathf.Max(0f, principal - outstanding);
        float progress = principal > 0f ? Mathf.Clamp01(repaid / principal) : 0f;

        if (homeOutstandingDebtText != null)
            homeOutstandingDebtText.text = "Rs. " + outstanding.ToString("N0");

        if (homeRepaidText != null)
            homeRepaidText.text = "Rs. " + repaid.ToString("N0");

        if (homeProgressPercentText != null)
            homeProgressPercentText.text = Mathf.RoundToInt(progress * 100f) + "%";

        if (homeProgressSlider != null)
            homeProgressSlider.value = progress;
    }

    private IEnumerator FetchDashboardFromApi()
    {
        string url = apiBaseUrl.TrimEnd('/') + "/dashboard";
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 5;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                var data = JsonUtility.FromJson<ApiDashboardResponse>(req.downloadHandler.text);
                if (data != null)
                {
                    if (homeOutstandingDebtText != null)
                        homeOutstandingDebtText.text = "Rs. " + data.outstanding_debt.ToString("N0");
                    if (homeRepaidText != null)
                        homeRepaidText.text = "Rs. " + data.repaid_amount.ToString("N0");
                    if (homeProgressPercentText != null)
                        homeProgressPercentText.text = Mathf.RoundToInt(data.repayment_progress * 100f) + "%";
                    if (homeProgressSlider != null)
                        homeProgressSlider.value = Mathf.Clamp01(data.repayment_progress);

                    _apiCropSummary = data.crop_summary;
                    _apiSchemesSummary = data.schemes_summary;
                    Debug.Log("[DebtSight API] Synced dashboard from external API.");
                }
            }
            else
            {
                Debug.LogWarning("[DebtSight API] Offline fallback active: " + req.error);
            }
        }
    }

    // --------------------------------------------------
    // TENURE SLIDER
    // --------------------------------------------------

    public void UpdateTenureLabel(float value)
    {
        if (tenureValueText == null)
            return;

        int months = Mathf.RoundToInt(value);
        tenureValueText.text = months + " Months";
    }

    // --------------------------------------------------
    // CALCULATE LOAN
    // --------------------------------------------------

    public void OnCalculateClicked()
    {
        if (bridge == null)
        {
            Debug.LogError("[DebtSight] DebtSightBridge is not assigned!");
            return;
        }

        if (amountInput == null || rateInput == null ||
            periodDropdown == null || tenureSlider == null)
        {
            Debug.LogError("[DebtSight] One or more loan input references are missing in Inspector!");
            return;
        }

        float principal;
        float rate;

        if (!float.TryParse(amountInput.text, NumberStyles.Float, CultureInfo.CurrentCulture, out principal) &&
            !float.TryParse(amountInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out principal))
        {
            Debug.LogError("[DebtSight] Please enter a valid loan amount.");
            return;
        }

        if (!float.TryParse(rateInput.text, NumberStyles.Float, CultureInfo.CurrentCulture, out rate) &&
            !float.TryParse(rateInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out rate))
        {
            Debug.LogError("[DebtSight] Please enter a valid interest rate.");
            return;
        }

        if (principal <= 0f || rate < 0f)
        {
            Debug.LogError("[DebtSight] Loan amount must be positive and interest rate cannot be negative.");
            return;
        }

        int tenureMonths = Mathf.RoundToInt(tenureSlider.value);
        if (tenureMonths < 1)
        {
            Debug.LogError("[DebtSight] Loan tenure must be at least one month.");
            return;
        }

        bridge.currentInput.principal = principal;
        bridge.currentInput.interestRate = rate;
        bridge.currentInput.tenureMonths = tenureMonths;

        bridge.currentInput.ratePeriod = periodDropdown.value == 0
            ? RatePeriod.Monthly
            : RatePeriod.Annual;

        if (bankMUDRAToggle != null && bankMUDRAToggle.isOn)
        {
            bridge.lenderType = 0;
            bridge.currentInput.interestMethod = InterestMethod.ReducingBalance;
        }
        else if (shgToggle != null && shgToggle.isOn)
        {
            bridge.lenderType = 1;
            bridge.currentInput.interestMethod = InterestMethod.ReducingBalance;
        }
        else if (informalToggle != null && informalToggle.isOn)
        {
            bridge.lenderType = 2;
            bridge.currentInput.interestMethod = InterestMethod.FlatRate;
        }
        else
        {
            bridge.lenderType = 2;
            bridge.currentInput.interestMethod = InterestMethod.FlatRate;
        }

        if (incomeBelow10k != null && incomeBelow10k.isOn)
            bridge.incomeBracket = 0;
        else if (income10kTo25k != null && income10kTo25k.isOn)
            bridge.incomeBracket = 1;
        else if (income25kTo50k != null && income25kTo50k.isOn)
            bridge.incomeBracket = 2;
        else if (incomeAbove50k != null && incomeAbove50k.isOn)
            bridge.incomeBracket = 3;
        else
            bridge.incomeBracket = 1;

        try
        {
            bridge.Recalculate();
        }
        catch (Exception ex)
        {
            Debug.LogError("[DebtSight] Loan calculation failed: " + ex.Message);
            return;
        }

        if (bridge.currentSchedule == null ||
            bridge.currentSchedule.monthlyBalance == null ||
            bridge.currentSchedule.monthlyBalance.Count == 0)
        {
            Debug.LogError("[DebtSight] Loan schedule could not be generated.");
            return;
        }

        if (emiText != null)
            emiText.text = "Monthly EMI: INR " + bridge.currentSchedule.monthlyPayment.ToString("N2");

        if (interestText != null)
            interestText.text = "Total Interest: INR " + bridge.currentSchedule.totalInterest.ToString("N2");

        if (riskText != null)
        {
            float riskPct = bridge.currentRisk * 100f;
            if (bridge.currentRisk >= 0.70f)
                riskText.text = $"Default Risk: <color=#FF3333>HIGH RISK ({riskPct:F0}%)</color>";
            else if (bridge.currentRisk >= 0.40f)
                riskText.text = $"Default Risk: <color=#FFAA00>MODERATE ({riskPct:F0}%)</color>";
            else
                riskText.text = $"Default Risk: <color=#176B37>LOW RISK ({riskPct:F0}%)</color>";
        }

        float savings = bridge.GetComparisonInterestSavings();
        if (savingsText != null)
        {
            savingsText.text = savings > 0f
                ? "Switching to a Bank / SHG loan saves INR " + savings.ToString("N0") + "!"
                : "Great rate! Your current loan is competitive.";
        }

        int totalMonths = bridge.currentSchedule.monthlyBalance.Count;

        if (timelineSlider != null)
        {
            timelineSlider.minValue = 1;
            timelineSlider.maxValue = totalMonths;
            timelineSlider.wholeNumbers = true;
            timelineSlider.SetValueWithoutNotify(1);
        }

        OnTimelineSliderChanged(1f);
        SaveOfflineState();
        ShowResultsScreen();

        Debug.Log("[DebtSight] Loan calculation and ML risk assessment completed successfully!");
    }

    // --------------------------------------------------
    // TIMELINE SLIDER
    // --------------------------------------------------

    public void OnTimelineSliderChanged(float monthValue)
    {
        if (bridge == null ||
            bridge.currentSchedule == null ||
            bridge.currentSchedule.monthlyBalance == null ||
            bridge.currentSchedule.monthlyBalance.Count == 0)
        {
            return;
        }

        int monthIndex = Mathf.Clamp(
            Mathf.RoundToInt(monthValue) - 1,
            0,
            bridge.currentSchedule.monthlyBalance.Count - 1
        );

        bridge.ScrubTimeline(monthIndex);
        UpdateHomeDashboard(monthIndex);
        SaveOfflineState();

        float remainingBalance = bridge.currentSchedule.monthlyBalance[monthIndex];

        if (timelineMonthText != null)
            timelineMonthText.text = "Month " + (monthIndex + 1) + ": Remaining INR " + remainingBalance.ToString("N0");
    }

    // --------------------------------------------------
    // SCREEN NAVIGATION METHODS
    // --------------------------------------------------

    public void ShowHomeScreen()
    {
        UpdateHomeDashboard(_currentMonthIndex);
        if (homeDashboardPanel != null) homeDashboardPanel.SetActive(true);
        if (loanInputPanel != null) loanInputPanel.SetActive(false);
        if (resultsOverlayPanel != null) resultsOverlayPanel.SetActive(false);
        if (arViewPanel != null) arViewPanel.SetActive(false);
        if (featureDetailPanel != null) featureDetailPanel.SetActive(false);
        if (visualizerObject != null) visualizerObject.SetActive(false);
    }

    public void ShowLoanInputScreen()
    {
        if (homeDashboardPanel != null) homeDashboardPanel.SetActive(false);
        if (loanInputPanel != null) loanInputPanel.SetActive(true);
        if (resultsOverlayPanel != null) resultsOverlayPanel.SetActive(false);
        if (arViewPanel != null) arViewPanel.SetActive(false);
        if (featureDetailPanel != null) featureDetailPanel.SetActive(false);
        if (visualizerObject != null) visualizerObject.SetActive(false);
    }

    public void ShowResultsScreen()
    {
        if (homeDashboardPanel != null) homeDashboardPanel.SetActive(false);
        if (loanInputPanel != null) loanInputPanel.SetActive(false);
        if (resultsOverlayPanel != null) resultsOverlayPanel.SetActive(true);
        if (arViewPanel != null) arViewPanel.SetActive(false);
        if (featureDetailPanel != null) featureDetailPanel.SetActive(false);
        if (visualizerObject != null) visualizerObject.SetActive(true);
    }

    public void OpenARView()
    {
        if (homeDashboardPanel != null) homeDashboardPanel.SetActive(false);
        if (loanInputPanel != null) loanInputPanel.SetActive(false);
        if (resultsOverlayPanel != null) resultsOverlayPanel.SetActive(false);
        if (arViewPanel != null) arViewPanel.SetActive(true);
        if (featureDetailPanel != null) featureDetailPanel.SetActive(false);
        if (visualizerObject != null) visualizerObject.SetActive(true);

        Debug.Log("[DebtSight] AR View Panel opened successfully.");
    }

    // 0=My Crops, 1=My Loans, 2=Schedule, 3=Insights, 4=Govt Schemes, 5=Profile, 6=Alerts
    public void OpenFeaturePage(int index)
    {
        if (homeDashboardPanel != null) homeDashboardPanel.SetActive(false);
        if (loanInputPanel != null) loanInputPanel.SetActive(false);
        if (resultsOverlayPanel != null) resultsOverlayPanel.SetActive(false);
        if (arViewPanel != null) arViewPanel.SetActive(false);
        if (visualizerObject != null) visualizerObject.SetActive(false);
        if (featureDetailPanel != null) featureDetailPanel.SetActive(true);

        if (detailTitleText == null || detailBodyText == null) return;

        switch (index)
        {
            case 0: // My Crops
                if (currentLanguage == 1)
                {
                    detailTitleText.text = "ನನ್ನ ಬೆಳೆಗಳು ಮತ್ತು ಆದಾಯ";
                    detailBodyText.text =
                        "<b>ಮುಖ್ಯ ಬೆಳೆ:</b> ಭತ್ತ (Paddy)\n" +
                        "ಬಿತ್ತನೆ: ಜೂನ್ 2026  |  ಕೊಯ್ಲು: ನವೆಂಬರ್ 2026\n\n" +
                        "<color=#176B37><b>ಅಂದಾಜು ಆದಾಯ:</b> Rs. 75,000</color>\n" +
                        "<color=#DC2626><b>ಕೃಷಿ ವೆಚ್ಚ:</b> Rs. 40,000</color>\n\n" +
                        "<b>ನಿವ್ವಳ ಲಾಭ:</b> Rs. 35,000";
                }
                else if (currentLanguage == 2)
                {
                    detailTitleText.text = "मेरी फसलें और आय";
                    detailBodyText.text =
                        "<b>मुख्य फसल:</b> धान (Paddy)\n" +
                        "बुवाई: जून 2026  |  कटाई: नवंबर 2026\n\n" +
                        "<color=#176B37><b>अनुमानित आय:</b> Rs. 75,000</color>\n" +
                        "<color=#DC2626><b>खेती खर्च:</b> Rs. 40,000</color>\n\n" +
                        "<b>शुद्ध लाभ:</b> Rs. 35,000";
                }
                else
                {
                    detailTitleText.text = "My Crops & Income";
                    detailBodyText.text = !string.IsNullOrEmpty(_apiCropSummary)
                        ? _apiCropSummary
                        : "<b>Primary Crop:</b> Paddy (Rice)\n" +
                          "Sowing: Jun 2026  |  Harvest: Nov 2026\n\n" +
                          "<color=#176B37><b>Estimated Income:</b> Rs. 75,000</color>\n" +
                          "<color=#DC2626><b>Farming Expenses:</b> Rs. 40,000</color>\n\n" +
                          "<b>Net Seasonal Surplus:</b> Rs. 35,000\n\n" +
                          "<i>Connect external API (data.gov.in / Agmarknet) for live mandi prices.</i>";
                }
                break;

            case 1: // Dynamic My Active Loan
                detailTitleText.text = currentLanguage == 1 ? "ನನ್ನ ಸಕ್ರಿಯ ಸಾಲ"
                    : (currentLanguage == 2 ? "मेरा सक्रिय कर्ज" : "My Active Loan");
                if (bridge != null && bridge.currentSchedule != null)
                {
                    string lenderName = bridge.lenderType == 0 ? "Bank / MUDRA"
                        : (bridge.lenderType == 1 ? "SHG" : "Informal Moneylender");
                    string riskLabel = bridge.currentRisk >= 0.70f ? "High Risk"
                        : (bridge.currentRisk >= 0.40f ? "Moderate Risk" : "Low Risk");

                    detailBodyText.text =
                        $"<b>Lender:</b> {lenderName}\n" +
                        $"<b>Principal:</b> Rs. {bridge.currentInput.principal:N0}\n" +
                        $"<b>Monthly EMI:</b> Rs. {bridge.currentSchedule.monthlyPayment:N2}\n" +
                        $"<b>Total Interest:</b> Rs. {bridge.currentSchedule.totalInterest:N2}\n" +
                        $"<b>Total Payable:</b> Rs. {bridge.currentSchedule.totalRepayment:N2}\n" +
                        $"<b>Effective APR:</b> {bridge.currentSchedule.effectiveAnnualRate:F1}%\n" +
                        $"<b>ML Risk:</b> {riskLabel} ({bridge.currentRisk * 100f:F0}%)";
                }
                break;

            case 2: // Dynamic Repayment Schedule
                detailTitleText.text = currentLanguage == 1 ? "ಮರುಪಾವತಿ ವೇಳಾಪಟ್ಟಿ"
                    : (currentLanguage == 2 ? "भुगतान समय-सारणी" : "Repayment Schedule");
                if (bridge != null && bridge.currentSchedule != null &&
                    bridge.currentSchedule.amortizationTable != null)
                {
                    var sb = new StringBuilder();
                    int limit = Mathf.Min(8, bridge.currentSchedule.amortizationTable.Count);
                    for (int i = 0; i < limit; i++)
                    {
                        var row = bridge.currentSchedule.amortizationTable[i];
                        sb.AppendLine($"<b>Month {row.month}:</b> Pay Rs. {row.payment:N0} | Bal Rs. {row.closingBalance:N0}");
                    }
                    if (bridge.currentSchedule.amortizationTable.Count > 8)
                        sb.AppendLine($"\n<i>...showing first 8 of {bridge.currentSchedule.amortizationTable.Count} months</i>");
                    detailBodyText.text = sb.ToString();
                }
                break;

            case 3: // Dynamic Financial Insights
                detailTitleText.text = currentLanguage == 1 ? "ಆರ್ಥಿಕ ಮಾಹಿತಿ"
                    : (currentLanguage == 2 ? "वित्तीय जानकारी" : "Financial Insights");
                if (bridge != null && bridge.currentSchedule != null)
                {
                    float savings = bridge.GetComparisonInterestSavings();
                    detailBodyText.text =
                        $"<b>Your Effective APR:</b> {bridge.currentSchedule.effectiveAnnualRate:F1}%\n" +
                        $"<b>Your Total Interest:</b> Rs. {bridge.currentSchedule.totalInterest:N2}\n\n" +
                        (savings > 0f
                            ? $"<color=#176B37><b>Formal Bank / SHG (12% p.a.) Saves:</b>\nRs. {savings:N0} in interest!</color>"
                            : "<color=#176B37><b>Great!</b> Your loan rate is competitive with formal bank rates.</color>");
                }
                break;

            case 4: // Dynamic Offline Govt Schemes Matcher (KCC 7% & PM MUDRA 10%)
                detailTitleText.text = currentLanguage == 1 ? "ಸರ್ಕಾರಿ ಕೃಷಿ ಯೋಜನೆಗಳು"
                    : (currentLanguage == 2 ? "सरकारी कृषि योजनाएं" : "Govt. Agricultural Schemes");

                if (!string.IsNullOrEmpty(_apiSchemesSummary))
                {
                    detailBodyText.text = _apiSchemesSummary;
                }
                else if (bridge != null && bridge.currentSchedule != null && bridge.currentInput != null)
                {
                    float p = bridge.currentInput.principal;
                    int n = bridge.currentInput.tenureMonths;

                    var kccSchedule = DebtSightMathEngine.Calculate(new LoanInput
                    {
                        principal = p,
                        interestRate = 7f,
                        ratePeriod = RatePeriod.Annual,
                        tenureMonths = n,
                        interestMethod = InterestMethod.ReducingBalance
                    });
                    float kccSavings = Mathf.Max(0f, bridge.currentSchedule.totalInterest - kccSchedule.totalInterest);

                    var mudraSchedule = DebtSightMathEngine.Calculate(new LoanInput
                    {
                        principal = p,
                        interestRate = 10f,
                        ratePeriod = RatePeriod.Annual,
                        tenureMonths = n,
                        interestMethod = InterestMethod.ReducingBalance
                    });
                    float mudraSavings = Mathf.Max(0f, bridge.currentSchedule.totalInterest - mudraSchedule.totalInterest);

                    string mudraTag = p <= 50000f ? " [Shishu Eligible <= Rs. 50,000]" : "";
                    string shgLine = bridge.incomeBracket <= 1
                        ? "<b>3. NRLM Self-Help Group (SHG)</b> — Recommended for < Rs. 25k/mo households\n"
                        : "<b>3. NRLM Self-Help Group (SHG)</b> — Low reducing-balance community loans\n";

                    detailBodyText.text =
                        $"<b>Live Scheme Match for Rs. {p:N0} ({n}m):</b>\n\n" +
                        $"<b>1. Kisan Credit Card (KCC @ 7% p.a.)</b>\n" +
                        $"• EMI: Rs. {kccSchedule.monthlyPayment:N0}/mo | Interest: Rs. {kccSchedule.totalInterest:N0}\n" +
                        $"<color=#176B37><b>• You Save: Rs. {kccSavings:N0} vs current loan!</b></color>\n\n" +
                        $"<b>2. PM MUDRA Yojana{mudraTag} (@ 10% p.a.)</b>\n" +
                        $"• EMI: Rs. {mudraSchedule.monthlyPayment:N0}/mo | Interest: Rs. {mudraSchedule.totalInterest:N0}\n" +
                        $"<color=#176B37><b>• You Save: Rs. {mudraSavings:N0} vs current loan!</b></color>\n\n" +
                        shgLine +
                        "\n<i>Documents: Aadhaar, Bank Passbook, Land Record (RTC/Pahani).</i>";
                }
                break;

            case 5: // Profile
                detailTitleText.text = currentLanguage == 1 ? "ಪ್ರೊಫೈಲ್ ಮತ್ತು ಸೆಟ್ಟಿಂಗ್ಸ್"
                    : (currentLanguage == 2 ? "प्रोफ़ाइल और सेटिंग्स" : "Profile & Settings");
                detailBodyText.text =
                    "<b>Name:</b> Ramesh Kumar\n" +
                    "<b>Farmer ID:</b> DS2027\n" +
                    "<b>District:</b> Bengaluru Rural, Karnataka\n\n" +
                    "<b>Preferred Language:</b> " + (currentLanguage == 1 ? "Kannada" : (currentLanguage == 2 ? "Hindi" : "English")) + "\n" +
                    "<b>Offline Storage:</b> Active (Saved on Device)\n" +
                    "<b>API Mode:</b> " + (useExternalApi ? apiBaseUrl : "Offline On-Device Engine") + "\n" +
                    "<b>App Version:</b> DebtSight v1.0 (AR + ML)";
                break;

            default: // 6 = Alerts (localized + dynamic)
                if (currentLanguage == 1)
                {
                    detailTitleText.text = "ಸೂಚನೆಗಳು ಮತ್ತು ಎಚ್ಚರಿಕೆ";
                    detailBodyText.text = bridge != null && bridge.currentSchedule != null
                        ? $"• <b>ಮುಂದಿನ EMI:</b> Rs. {bridge.currentSchedule.monthlyPayment:N2}\n\n" +
                          $"• <b>ಸಾಲದ ಅಪಾಯ:</b> {bridge.currentRisk * 100f:F0}%\n\n" +
                          "• <b>ಸಲಹೆ:</b> ಬಡ್ಡಿ ಸಾಲದ ಬದಲು ಬ್ಯಾಂಕ್ ಅಥವಾ SHG ಸಾಲವನ್ನು ಪರಿಶೀಲಿಸಿ."
                        : "ಯಾವುದೇ ಹೊಸ ಎಚ್ಚರಿಕೆಗಳಿಲ್ಲ.";
                }
                else if (currentLanguage == 2)
                {
                    detailTitleText.text = "सूचनाएं और अलर्ट";
                    detailBodyText.text = bridge != null && bridge.currentSchedule != null
                        ? $"• <b>अगली किस्त (EMI):</b> Rs. {bridge.currentSchedule.monthlyPayment:N2}\n\n" +
                          $"• <b>डिफ़ॉल्ट जोखिम:</b> {bridge.currentRisk * 100f:F0}%\n\n" +
                          "• <b>सलाह:</b> साहूकार के बजाय बैंक या SHG लोन की तुलना करें।"
                        : "कोई नया अलर्ट नहीं।";
                }
                else
                {
                    detailTitleText.text = "Notifications & Alerts";
                    if (bridge != null && bridge.currentSchedule != null)
                    {
                        detailBodyText.text =
                            $"• <b>Next EMI Due:</b> Rs. {bridge.currentSchedule.monthlyPayment:N2}\n\n" +
                            $"• <b>Current ML Risk:</b> {bridge.currentRisk * 100f:F0}%\n\n" +
                            "• <b>Tip:</b> Scrub the AR timeline to see how each monthly payment reduces your debt burden.";
                    }
                }
                break;
        }
    }

    // --------------------------------------------------
    // LANGUAGE LOCALIZATION (0=EN, 1=KN, 2=HI)
    // --------------------------------------------------

    public void OnLanguageChanged(int index)
    {
        currentLanguage = index;
        ApplyLanguage();
        SaveOfflineState();
    }

    public void CycleLanguage()
    {
        currentLanguage = (currentLanguage + 1) % 3;
        if (languageDropdown != null)
            languageDropdown.SetValueWithoutNotify(currentLanguage);
        ApplyLanguage();
        SaveOfflineState();
    }

    public void ApplyLanguage()
    {
        switch (currentLanguage)
        {
            case 1: // Kannada
                if (langButtonText != null) langButtonText.text = "ಕನ್ನಡ";
                if (welcomeText != null) welcomeText.text = "ನಮಸ್ಕಾರ, ರೈತರೆ!";
                if (welcomeSubText != null) welcomeSubText.text = "ನಿಮ್ಮ ಸಾಲವನ್ನು ಬುದ್ಧಿವಂತಿಕೆಯಿಂದ ನಿರ್ವಹಿಸಿ";
                if (debtLabelText != null) debtLabelText.text = "ಒಟ್ಟು ಬಾಕಿ ಸಾಲ";
                if (repaidLabelText != null) repaidLabelText.text = "ಮರುಪಾವತಿ";
                if (progressLabelText != null) progressLabelText.text = "ಮರುಪಾವತಿ ಪ್ರಗತಿ";
                if (alertButtonText != null) alertButtonText.text = "ಎಚ್ಚರಿಕೆ";
                if (btnCropsText != null) btnCropsText.text = "ನನ್ನ ಬೆಳೆಗಳು";
                if (btnLoansText != null) btnLoansText.text = "ನನ್ನ ಸಾಲಗಳು";
                if (btnRiskCheckText != null) btnRiskCheckText.text = "AI ಅಪಾಯ ಪರೀಕ್ಷೆ";
                if (btnScheduleText != null) btnScheduleText.text = "ಪಾವತಿ ವೇಳಾಪಟ್ಟಿ";
                if (btnInsightsText != null) btnInsightsText.text = "ಆರ್ಥಿಕ ಮಾಹಿತಿ";
                if (btnSchemesText != null) btnSchemesText.text = "ಸರ್ಕಾರಿ ಯೋಜನೆಗಳು";
                if (navHomeText != null) navHomeText.text = "ಮುಖಪುಟ";
                if (navLoansText != null) navLoansText.text = "ಸಾಲ";
                if (navInsightsText != null) navInsightsText.text = "ಮಾಹಿತಿ";
                if (navProfileText != null) navProfileText.text = "ಪ್ರೊಫೈಲ್";
                break;

            case 2: // Hindi
                if (langButtonText != null) langButtonText.text = "हिंदी";
                if (welcomeText != null) welcomeText.text = "नमस्कार, किसान भाई!";
                if (welcomeSubText != null) welcomeSubText.text = "अपने कर्ज को समझदारी से प्रबंधित करें";
                if (debtLabelText != null) debtLabelText.text = "कुल बकाया कर्ज";
                if (repaidLabelText != null) repaidLabelText.text = "चुकाया गया";
                if (progressLabelText != null) progressLabelText.text = "भुगतान प्रगति";
                if (alertButtonText != null) alertButtonText.text = "सूचना";
                if (btnCropsText != null) btnCropsText.text = "मेरी फसलें";
                if (btnLoansText != null) btnLoansText.text = "मेरे कर्ज";
                if (btnRiskCheckText != null) btnRiskCheckText.text = "AI जोखिम जांच";
                if (btnScheduleText != null) btnScheduleText.text = "भुगतान समय-सारणी";
                if (btnInsightsText != null) btnInsightsText.text = "वित्तीय जानकारी";
                if (btnSchemesText != null) btnSchemesText.text = "सरकारी योजनाएं";
                if (navHomeText != null) navHomeText.text = "होम";
                if (navLoansText != null) navLoansText.text = "कर्ज";
                if (navInsightsText != null) navInsightsText.text = "जानकारी";
                if (navProfileText != null) navProfileText.text = "प्रोफ़ाइल";
                break;

            default: // English
                if (langButtonText != null) langButtonText.text = "English";
                if (welcomeText != null) welcomeText.text = "Namaskara, Raitharee!";
                if (welcomeSubText != null) welcomeSubText.text = "Let's manage your loans wisely";
                if (debtLabelText != null) debtLabelText.text = "Total Outstanding Debt";
                if (repaidLabelText != null) repaidLabelText.text = "Repaid";
                if (progressLabelText != null) progressLabelText.text = "Repayment Progress";
                if (alertButtonText != null) alertButtonText.text = "Alert";
                if (btnCropsText != null) btnCropsText.text = "My Crops";
                if (btnLoansText != null) btnLoansText.text = "My Loans";
                if (btnRiskCheckText != null) btnRiskCheckText.text = "AI Risk Check";
                if (btnScheduleText != null) btnScheduleText.text = "Repayment Schedule";
                if (btnInsightsText != null) btnInsightsText.text = "Financial Insights";
                if (btnSchemesText != null) btnSchemesText.text = "Govt Schemes";
                if (navHomeText != null) navHomeText.text = "Home";
                if (navLoansText != null) navLoansText.text = "Loans";
                if (navInsightsText != null) navInsightsText.text = "Insights";
                if (navProfileText != null) navProfileText.text = "Profile";
                break;
        }
    }

    public void BackToHome() => ShowHomeScreen();
    public void BackToResults() => ShowResultsScreen();
    public void BackToLoanInput() => ShowLoanInputScreen();
}