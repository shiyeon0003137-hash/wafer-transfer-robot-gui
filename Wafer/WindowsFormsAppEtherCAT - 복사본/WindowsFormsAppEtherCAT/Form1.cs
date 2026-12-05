
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using IEG3268_Dll;
using System.IO;
using System.Globalization;
using System.Threading;

namespace WindowsFormsAppEtherCAT
{
    public partial class Form1 : Form
    {
        IEG3268 EtherCAT_M = new IEG3268();
        bool Connect_OK = false;
        IRobotDriver robot = new SimRobotDriver();
        WaferTransfer xfer;
        CancellationTokenSource cts = new CancellationTokenSource();

        // 현재 선택된 챔버
        private string selectedChamber = "A";

        // 레시피를 불러오거나 화면에 표시하는 중인지 확인
        private bool loadingRecipe = false;

        // 챔버별 레시피 저장소
        private Dictionary<string, RecipeData> recipes =
            new Dictionary<string, RecipeData>();

        // 레시피 데이터 구조
        private class RecipeData
        {
            public string RecipeID;
            public string ProcessType;
            public decimal Temperature;
            public decimal ProcessTime;
            public decimal Pressure;
            public bool IsSaved;
            public bool IsApplied;
            public DateTime LastModified;
        }

        public Form1()
        {
            InitializeComponent();

            btnRcp.Click += btnRcp_Click;
            btnIO.Click += btnIO_Click;

            InitializeRecipeManager();

            ShowPage("MAIN");
            SetMenuStyle(btnMain);


            xfer = new WaferTransfer(robot);
            SystemLog.Added += entry => lstSystemLog.Items.Insert(0, entry.Time.ToString("HH:mm:ss") + "  " + entry.Message);
            SystemLog.Add("INFO", "장비 대기 상태입니다. (MODE SIM)");


        }


        // 프로그램 시작
        private void Form1_Load(object sender, EventArgs e)
        {
            label2.Text = "NG";
            Connect_OK = false;
        }

        // 연결
        private void button1_Click(object sender, EventArgs e)
        {
            if (Connect_OK == false)
            {
                if (EtherCAT_M.CIFX_50RE_Connect() == true)
                {
                    lblEcatStatus.Text = "Connect";
                    Connect_OK = true;

                    EtherCAT_M.ReadData_Send_Start(300);
                    EtherCAT_M.ReadData_Timer_Start();
                }
                else
                {
                    label2.Text = "Disconnect";
                    Connect_OK = false;
                }
            }
        }

        // 연결 해제
        private void button2_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.CIFX_50RE_Disconnect();

                Connect_OK = false;
                lblEcatStatus.Text = "OFF";
            }
        }
        private void SetMenuStyle(Button selectedButton)
        {
            Button[] buttons =
            {
        btnMain, btnManu, btnAuto, btnRcp,
        btnWfr, btnAlm, btnLog, btnIO
    };

            foreach (Button btn in buttons)
            {
                btn.BackColor = ColorTranslator.FromHtml("#49365F");
                btn.ForeColor = Color.White;
            }

            selectedButton.BackColor = ColorTranslator.FromHtml("#BDA8D8");
            selectedButton.ForeColor = ColorTranslator.FromHtml("#30213F");
        }

        private void ShowPage(string pageName)
        {
            // 중앙 화면
            pnlMain.Visible = false;
            pnlManu.Visible = false;

            // MAIN 내부 장비 화면
            pnlRobot.Visible = false;
            pnlFouoB.Visible = false;
            pnlFoupA.Visible = false;
            pnlChamberB.Visible = false;
            pnlChamberC.Visible = false;
            panel6.Visible = false;
            pnlRcp.Visible = false;

            // 오른쪽 정보 패널
            panel4.Visible = false;
            pnlChamberA.Visible = false;

            // MANU 정보
            pnlManualInterlock.Visible = false;
            lblManualTitle.Visible = false;
            lblManualUnit.Visible = false;
            lblManualCommand.Visible = false;
            lblManualStatus.Visible = false;
            lblManualMode.Visible = false;

            // RCP 정보
            pnlRcpInfo.Visible = false;

            // 공통 하단 영역은 항상 표시
            panel7.Visible = true;
            panel5.Visible = true;

            if (pageName == "MAIN")
            {
                pnlMain.Visible = true;

                pnlRobot.Visible = true;
                pnlFouoB.Visible = true;
                pnlFoupA.Visible = true;
                pnlChamberB.Visible = true;
                pnlChamberC.Visible = true;
                panel6.Visible = true;

                panel4.Visible = true;

                pnlMain.BringToFront();
                panel4.BringToFront();
            }
            else if (pageName == "MANU")
            {
                pnlManu.Visible = true;
                pnlChamberA.Visible = true;

                pnlManualInterlock.Visible = true;
                lblManualTitle.Visible = true;
                lblManualUnit.Visible = true;
                lblManualCommand.Visible = true;
                lblManualStatus.Visible = true;
                lblManualMode.Visible = true;

                pnlManu.BringToFront();
                pnlChamberA.BringToFront();
            }
            else if (pageName == "RCP")
            {
                pnlMain.Visible = true;
                pnlRcp.Visible = true;

                pnlChamberA.Visible = true;
                pnlRcpInfo.Visible = true;

                pnlRcp.Size = pnlMain.ClientSize;

                pnlMain.BringToFront();
                pnlRcp.BringToFront();
                pnlChamberA.BringToFront();
            }

            lblOpValue.Text = pageName;
        }

        // ==============================
        // RCP RECIPE MANAGEMENT
        // ==============================

        // 레시피 파일 경로
        private string RecipeFilePath
        {
            get
            {
                return Path.Combine(
                    Application.StartupPath,
                    "Recipes.txt");
            }
        }

        // 레시피 관리 초기화
        private void InitializeRecipeManager()
        {
            // 챔버별 기본 레시피
            recipes["A"] = new RecipeData
            {
                RecipeID = "RCP-ETCH-01",
                ProcessType = "ETCHING",
                Temperature = 80,
                ProcessTime = 60,
                Pressure = 50
            };

            recipes["B"] = new RecipeData
            {
                RecipeID = "RCP-DEP-01",
                ProcessType = "DEPOSITION",
                Temperature = 350,
                ProcessTime = 90,
                Pressure = 200
            };

            recipes["C"] = new RecipeData
            {
                RecipeID = "RCP-ANN-01",
                ProcessType = "ANNEALING",
                Temperature = 400,
                ProcessTime = 120,
                Pressure = 760000
            };

            // 저장된 레시피 불러오기
            LoadRecipesFromFile();

            // 버튼 이벤트 연결
            btnRcpA.Click += btnRcpA_Click;
            btnRcpB.Click += btnRcpB_Click;
            btnRcpC.Click += btnRcpC_Click;

            btnRcpReset.Click += btnRcpReset_Click;
            btnRcpSave.Click += btnRcpSave_Click;
            btnRcpApply.Click += btnRcpApply_Click;

            // 입력값 변경 감지
            txtRecipeID.TextChanged += RecipeValueChanged;
            numTemperature.ValueChanged += RecipeValueChanged;
            numProcessTime.ValueChanged += RecipeValueChanged;
            numPressure.ValueChanged += RecipeValueChanged;

            // 최초 선택
            SelectRecipe("A");
        }

        // 챔버 선택 버튼
        private void btnRcpA_Click(object sender, EventArgs e)
        {
            SelectRecipe("A");
        }

        private void btnRcpB_Click(object sender, EventArgs e)
        {
            SelectRecipe("B");
        }

        private void btnRcpC_Click(object sender, EventArgs e)
        {
            SelectRecipe("C");
        }

        // 챔버 선택 및 레시피 표시
        private void SelectRecipe(string chamber)
        {
            selectedChamber = chamber;

            RecipeData recipe = recipes[chamber];

            loadingRecipe = true;

            txtRecipeID.Text = recipe.RecipeID;
            numTemperature.Value = recipe.Temperature;
            numProcessTime.Value = recipe.ProcessTime;
            numPressure.Value = recipe.Pressure;

            lblProcessType.Text = recipe.ProcessType;
            lblSelectedChamber.Text = "CHAMBER " + chamber;

            loadingRecipe = false;

            // 선택 버튼 색상
            Color normalColor = ColorTranslator.FromHtml("#49365F");
            Color selectedColor = ColorTranslator.FromHtml("#BDA8D8");

            btnRcpA.BackColor = normalColor;
            btnRcpB.BackColor = normalColor;
            btnRcpC.BackColor = normalColor;

            btnRcpA.ForeColor = Color.White;
            btnRcpB.ForeColor = Color.White;
            btnRcpC.ForeColor = Color.White;

            Button selectedButton = btnRcpA;

            if (chamber == "B")
                selectedButton = btnRcpB;

            if (chamber == "C")
                selectedButton = btnRcpC;

            selectedButton.BackColor = selectedColor;
            selectedButton.ForeColor = Color.FromArgb(48, 33, 63);

            UpdateRecipeInfo();
        }

        // 입력값 변경 감지
        private void RecipeValueChanged(object sender, EventArgs e)
        {
            if (loadingRecipe)
                return;

            RecipeData recipe = recipes[selectedChamber];

            recipe.RecipeID = txtRecipeID.Text.Trim();
            recipe.Temperature = numTemperature.Value;
            recipe.ProcessTime = numProcessTime.Value;
            recipe.Pressure = numPressure.Value;

            recipe.IsSaved = false;
            recipe.IsApplied = false;

            UpdateRecipeInfo();
        }

        // 레시피 상태 표시
        private void UpdateRecipeInfo()
        {
            RecipeData recipe = recipes[selectedChamber];

            lblSelectedChamber.Text =
                "CHAMBER " + selectedChamber;

            if (recipe.IsApplied)
            {
                lblRecipeStatus.Text = "APPLIED";
                lblRecipeMessage.Text = "RECIPE APPLIED - SIM";
            }
            else if (recipe.IsSaved)
            {
                lblRecipeStatus.Text = "SAVED";
                lblRecipeMessage.Text = "RECIPE SAVED";
            }
            else
            {
                lblRecipeStatus.Text = "NOT SAVED";
                lblRecipeMessage.Text = "UNSAVED CHANGES";
            }

            lblRecipeMode.Text = "SIMULATION ONLY";

            if (recipe.LastModified != DateTime.MinValue)
            {
                lblLastModified.Text =
                    "LAST MODIFIED : " +
                    recipe.LastModified.ToString("yyyy-MM-dd HH:mm:ss");
            }
            else
            {
                lblLastModified.Text = "LAST MODIFIED : ---";
            }

            // 오른쪽 정보 글자색
            lblSelectedChamber.ForeColor = Color.White;
            lblRecipeStatus.ForeColor = Color.White;
            lblRecipeMode.ForeColor = Color.White;
            lblLastModified.ForeColor = Color.White;
            lblRecipeMessage.ForeColor = Color.White;
        }

        // RESET
        private void btnRcpReset_Click(object sender, EventArgs e)
        {
            RecipeData defaultRecipe = GetDefaultRecipe(selectedChamber);

            recipes[selectedChamber] = defaultRecipe;

            SelectRecipe(selectedChamber);
        }

        // 챔버 기본 레시피 반환
        private RecipeData GetDefaultRecipe(string chamber)
        {
            if (chamber == "A")
            {
                return new RecipeData
                {
                    RecipeID = "RCP-ETCH-01",
                    ProcessType = "ETCHING",
                    Temperature = 80,
                    ProcessTime = 60,
                    Pressure = 50
                };
            }

            if (chamber == "B")
            {
                return new RecipeData
                {
                    RecipeID = "RCP-DEP-01",
                    ProcessType = "DEPOSITION",
                    Temperature = 350,
                    ProcessTime = 90,
                    Pressure = 200
                };
            }

            return new RecipeData
            {
                RecipeID = "RCP-ANN-01",
                ProcessType = "ANNEALING",
                Temperature = 400,
                ProcessTime = 120,
                Pressure = 760000
            };
        }

        // SAVE
        private void btnRcpSave_Click(object sender, EventArgs e)
        {
            RecipeData recipe = recipes[selectedChamber];

            if (string.IsNullOrWhiteSpace(recipe.RecipeID))
            {
                MessageBox.Show("Recipe ID를 입력해 주세요.");
                txtRecipeID.Focus();
                return;
            }

            if (recipe.RecipeID.Contains("|") ||
                recipe.RecipeID.Contains("\t") ||
                recipe.RecipeID.Contains("\n"))
            {
                MessageBox.Show("Recipe ID에 특수 구분 문자를 사용할 수 없습니다.");
                return;
            }

            recipe.IsSaved = true;
            recipe.IsApplied = false;
            recipe.LastModified = DateTime.Now;

            SaveRecipesToFile();

            UpdateRecipeInfo();

            MessageBox.Show(
                "CHAMBER " + selectedChamber +
                " 레시피가 저장되었습니다.");
        }

        // APPLY
        private void btnRcpApply_Click(object sender, EventArgs e)
        {
            RecipeData recipe = recipes[selectedChamber];

            if (!recipe.IsSaved)
            {
                MessageBox.Show("먼저 SAVE를 실행해 주세요.");
                return;
            }

            recipe.IsApplied = true;

            SaveRecipesToFile();

            UpdateRecipeInfo();

            MessageBox.Show(
                "CHAMBER " + selectedChamber +
                " 레시피가 적용되었습니다. (SIM)");
        }

        // 파일 저장
        private void SaveRecipesToFile()
        {
            List<string> lines = new List<string>();

            foreach (var item in recipes)
            {
                RecipeData r = item.Value;

                string line = string.Join("\t",
                    item.Key,
                    r.RecipeID,
                    r.ProcessType,
                    r.Temperature.ToString(CultureInfo.InvariantCulture),
                    r.ProcessTime.ToString(CultureInfo.InvariantCulture),
                    r.Pressure.ToString(CultureInfo.InvariantCulture),
                    r.IsSaved.ToString(),
                    r.IsApplied.ToString(),
                    r.LastModified.ToString("o"));

                lines.Add(line);
            }

            File.WriteAllLines(RecipeFilePath, lines);
        }

        // 파일 불러오기
        private void LoadRecipesFromFile()
        {
            if (!File.Exists(RecipeFilePath))
                return;

            string[] lines = File.ReadAllLines(RecipeFilePath);

            foreach (string line in lines)
            {
                string[] data = line.Split('\t');

                if (data.Length != 9)
                    continue;

                if (!recipes.ContainsKey(data[0]))
                    continue;

                decimal temperature;
                decimal processTime;
                decimal pressure;
                bool isSaved;
                bool isApplied;
                DateTime modified;

                if (!decimal.TryParse(data[3], NumberStyles.Number,
                    CultureInfo.InvariantCulture, out temperature))
                    continue;

                if (!decimal.TryParse(data[4], NumberStyles.Number,
                    CultureInfo.InvariantCulture, out processTime))
                    continue;

                if (!decimal.TryParse(data[5], NumberStyles.Number,
                    CultureInfo.InvariantCulture, out pressure))
                    continue;

                if (!bool.TryParse(data[6], out isSaved))
                    continue;

                if (!bool.TryParse(data[7], out isApplied))
                    continue;

                if (!DateTime.TryParse(data[8], null,
                    DateTimeStyles.RoundtripKind, out modified))
                    modified = DateTime.MinValue;

                recipes[data[0]] = new RecipeData
                {
                    RecipeID = data[1],
                    ProcessType = data[2],
                    Temperature = temperature,
                    ProcessTime = processTime,
                    Pressure = pressure,
                    IsSaved = isSaved,
                    IsApplied = isApplied,
                    LastModified = modified
                };
            }
        }

        // A 작업등 ON
        private void btnAlightON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(3, true);
            }
        }



        // A 작업등 OFF
        private void btnAlightOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(3, false);
            }
        }

        // A 도어 UP (닫기)
        private void btnAdoorup_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(5, false);
                EtherCAT_M.Digital_Output(4, true);
            }
        }

        // A 도어 DOWN (열기)
        private void btnAdoordown_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(4, false);
                EtherCAT_M.Digital_Output(5, true);
            }
        }

        // B 도어 DOWN (열기)
        private void btnBdoordown_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(7, false);
                EtherCAT_M.Digital_Output(8, true);
            }
        }

        // B 도어 UP (닫기)
        private void btnBdoorup_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(8, false);
                EtherCAT_M.Digital_Output(7, true);
            }
        }

        // B 작업등 OFF
        private void btnBlightOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(6, false);
            }
        }

        // B 작업등 ON
        private void btnBlightON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(6, true);
            }
        }

        // C 도어 DOWN (열기)
        private void btnCdoordown_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(10, false);
                EtherCAT_M.Digital_Output(11, true);
            }
        }

        // C 도어 UP (닫기)
        private void btnCdoorup_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(11, false);
                EtherCAT_M.Digital_Output(10, true);
            }
        }

        // C 작업등 OFF
        private void btnClightOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(9, false);
            }
        }

        // C 작업등 ON
        private void btnClightON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(9, true);
            }
        }

        // 전체 ON (작업등 ON + 도어 닫기)
        private void btnAllON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                // 작업등 ON
                EtherCAT_M.Digital_Output(3, true);
                EtherCAT_M.Digital_Output(6, true);
                EtherCAT_M.Digital_Output(9, true);

                // 빨강, 노랑, 초록불 ON
                EtherCAT_M.Digital_Output(0, true);
                EtherCAT_M.Digital_Output(1, true);
                EtherCAT_M.Digital_Output(2, true);

                // 도어 UP (닫기): 반대 방향 먼저 OFF
                EtherCAT_M.Digital_Output(5, false);
                EtherCAT_M.Digital_Output(4, true);

                EtherCAT_M.Digital_Output(8, false);
                EtherCAT_M.Digital_Output(7, true);

                EtherCAT_M.Digital_Output(11, false);
                EtherCAT_M.Digital_Output(10, true);
            }
        }

        // 전체 OFF (작업등, 도어 출력, 타워램프 OFF)
        private void btnAllOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                // 작업등 OFF
                EtherCAT_M.Digital_Output(3, false);
                EtherCAT_M.Digital_Output(6, false);
                EtherCAT_M.Digital_Output(9, false);

                // 도어 출력 OFF
                EtherCAT_M.Digital_Output(4, false);
                EtherCAT_M.Digital_Output(5, false);
                EtherCAT_M.Digital_Output(7, false);
                EtherCAT_M.Digital_Output(8, false);
                EtherCAT_M.Digital_Output(10, false);
                EtherCAT_M.Digital_Output(11, false);

                // 타워램프 OFF
                EtherCAT_M.Digital_Output(0, false);
                EtherCAT_M.Digital_Output(1, false);
                EtherCAT_M.Digital_Output(2, false);
            }
        }

        // 전체 도어 UP (전체 닫기)
        private void btnAllup_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                // A 닫기
                EtherCAT_M.Digital_Output(5, false);
                EtherCAT_M.Digital_Output(4, true);

                // B 닫기
                EtherCAT_M.Digital_Output(8, false);
                EtherCAT_M.Digital_Output(7, true);

                // C 닫기
                EtherCAT_M.Digital_Output(11, false);
                EtherCAT_M.Digital_Output(10, true);
            }
        }

        // 전체 도어 DOWN (전체 열기)
        private void btnAlldown_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                // A 열기
                EtherCAT_M.Digital_Output(4, false);
                EtherCAT_M.Digital_Output(5, true);

                // B 열기
                EtherCAT_M.Digital_Output(7, false);
                EtherCAT_M.Digital_Output(8, true);

                // C 열기
                EtherCAT_M.Digital_Output(10, false);
                EtherCAT_M.Digital_Output(11, true);
            }
        }

        // 타워 램프 전체 ON
        private void button19_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(0, true);
                EtherCAT_M.Digital_Output(1, true);
                EtherCAT_M.Digital_Output(2, true);
            }
        }

        // 타워 램프 전체 OFF
        private void button20_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(0, false);
                EtherCAT_M.Digital_Output(1, false);
                EtherCAT_M.Digital_Output(2, false);
            }
        }

        // 빨간 램프 ON
        private void btnRedON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(0, true);
            }
        }

        // 빨간 램프 OFF
        private void btnRedOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(0, false);
            }
        }

        // 노란 램프 ON
        private void btnYellowON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(1, true);
            }
        }

        // 노란 램프 OFF
        private void btnYellowOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(1, false);
            }
        }

        // 초록 램프 ON
        private void btnGreenON_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(2, true);
            }
        }

        // 초록 램프 OFF
        private void btnGreenOFF_Click(object sender, EventArgs e)
        {
            if (Connect_OK == true)
            {
                EtherCAT_M.Digital_Output(2, false);
            }
        }


        // 화면
        private void btnMain_Click(object sender, EventArgs e)
        {
            ShowPage("MAIN");
            SetMenuStyle(btnMain);
        }

        private void btnManu_Click(object sender, EventArgs e)
        {
            ShowPage("MANU");
            SetMenuStyle(btnManu);
        }

        private void btnAuto_Click(object sender, EventArgs e)
        {
            ShowPage("AUTO");
            SetMenuStyle(btnAuto);
        }

        private void btnRcp_Click(object sender, EventArgs e)
        {
            ShowPage("RCP");
            SetMenuStyle(btnRcp);
        }

        private void btnWfr_Click(object sender, EventArgs e)
        {
            ShowPage("WFR");
            SetMenuStyle(btnWfr);
        }

        private void btnAlm_Click(object sender, EventArgs e)
        {
            ShowPage("ALM");
            SetMenuStyle(btnAlm);
        }

        private void btnLog_Click(object sender, EventArgs e)
        {
            ShowPage("LOG");
            SetMenuStyle(btnLog);
        }

        private void btnIO_Click(object sender, EventArgs e)
        {
            ShowPage("I/O");
            SetMenuStyle(btnIO);

            pnlMain.Visible = false;
            pnlManu.Visible = false;
            pnlIO.Visible = false;
            pnlRcp.Visible = false;

            pnlIO.Visible = true;
            pnlIO.BringToFront();
        }

        private void numTemperature_ValueChanged(object sender, EventArgs e)
        {

        }

        private void lblSelectedChamber_Click(object sender, EventArgs e)
        {

        }
        private void chkReal_CheckedChanged(object sender, EventArgs e)
        {
            if (chkReal.Checked && !Connect_OK)
            {
                MessageBox.Show("먼저 Connect로 EtherCAT을 연결하세요.");
                chkReal.Checked = false;
                return;
            }

            robot = chkReal.Checked ? (IRobotDriver)new RealRobotDriver(EtherCAT_M) : new SimRobotDriver();
            xfer = new WaferTransfer(robot);
            SystemLog.Add("INFO", chkReal.Checked ? "MODE REAL" : "MODE SIM");
        }

        private void tmrClock_Tick(object sender, EventArgs e)
        {
            lblClock.Text = DateTime.Now.ToString("HH:mm:ss");
        }

        async Task Run(Func<CancellationToken, Task> job)
        {
            if (robot == null) robot = new SimRobotDriver();
            if (xfer == null) xfer = new WaferTransfer(robot);

            cts?.Dispose();
            cts = new CancellationTokenSource();

            try
            {
                await job(cts.Token);
            }
            catch (OperationCanceledException)
            {
                SystemLog.Add("WARN", "중단됨");
            }
            catch (Exception ex)
            {
                SystemLog.Add("ALARM", ex.Message);
                MessageBox.Show(ex.Message, "로봇 제어 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void btnTestHome_Click(object sender, EventArgs e)
        {
            await Run(ct => robot.HomeAsync(ct));
        }

        // 슬롯 1번 사용 (0이 아니라 1이어야 함)
        private async void btnTestPick_Click(object sender, EventArgs e)
        {
            await Run(ct => xfer.PickAsync(Place.FoupA, 1, ct));
        }

        private async void btnTestPlace_Click(object sender, EventArgs e)
        {
            await Run(ct => xfer.PlaceAsync(Place.ChamberA, 1, ct));
        }

        private async void btnTestAll_Click(object sender, EventArgs e)
        {
            await Run(ct => xfer.TransferAsync(Place.FoupA, 1, Place.ChamberA, 1, ct));
        }

        private void btnTestStop_Click(object sender, EventArgs e)
        {
            cts?.Cancel();
        }
    }
}
