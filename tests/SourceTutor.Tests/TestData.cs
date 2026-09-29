using SourceTutor.Core.Analysis;
using SourceTutor.Core.Models;

namespace SourceTutor.Tests;

/// <summary>
/// テストで使う小さなソリューション（メモリ上）。
/// 「ライブラリ + WinForms アプリ + テスト + SQL」という、この道具が想定する典型構成を再現する。
/// </summary>
internal static class TestData
{
    public const string SolutionContent = """
        Microsoft Visual Studio Solution File, Format Version 12.00
        # Visual Studio Version 17
        Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Sample.Core", "src\Sample.Core\Sample.Core.csproj", "{11111111-1111-1111-1111-111111111111}"
        EndProject
        Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Sample.App", "src\Sample.App\Sample.App.csproj", "{22222222-2222-2222-2222-222222222222}"
        EndProject
        Global
        EndGlobal
        """;

    public const string CoreProjectContent = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
            <RootNamespace>Sample.Core</RootNamespace>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.Data.SqlClient" Version="7.1.0" />
          </ItemGroup>
        </Project>
        """;

    public const string AppProjectContent = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>WinExe</OutputType>
            <TargetFramework>net10.0-windows</TargetFramework>
            <UseWindowsForms>true</UseWindowsForms>
            <RootNamespace>Sample.App</RootNamespace>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="..\Sample.Core\Sample.Core.csproj" />
          </ItemGroup>
        </Project>
        """;

    public const string CustomerModelContent = """
        namespace Sample.Core.Models;

        /// <summary>顧客 1 件。</summary>
        public sealed class Customer
        {
            public int CustomerId { get; set; }
            public string Name { get; set; } = string.Empty;
            public CustomerRank Rank { get; set; }
        }

        /// <summary>顧客の区分。</summary>
        public enum CustomerRank
        {
            Normal = 0,
            Gold,
            Platinum,
        }
        """;

    public const string RepositoryContent = """
        using Microsoft.Data.SqlClient;
        using Sample.Core.Models;

        namespace Sample.Core.Repositories;

        /// <summary>顧客テーブルの読み書き。</summary>
        public sealed class CustomerRepository
        {
            private readonly string _connectionString;

            public CustomerRepository(string connectionString)
            {
                _connectionString = connectionString;
            }

            /// <summary>全件取得する。</summary>
            public List<Customer> GetAll()
            {
                var list = new List<Customer>();
                using var connection = new SqlConnection(_connectionString);
                connection.Open();
                using var command = new SqlCommand("SELECT customer_id, name FROM t_customer", connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new Customer { CustomerId = reader.GetInt32(0), Name = reader.GetString(1) });
                }

                return list;
            }

            public int Count => GetAll().Count;
        }
        """;

    public const string MainFormContent = """
        using Sample.Core.Models;
        using Sample.Core.Repositories;

        namespace Sample.App.Forms;

        /// <summary>顧客一覧の画面。</summary>
        public partial class MainForm : Form
        {
            private readonly CustomerRepository _repository;

            public MainForm(CustomerRepository repository)
            {
                _repository = repository;
                InitializeComponent();
            }

            private void MainForm_Load(object sender, EventArgs e)
            {
                foreach (Customer customer in _repository.GetAll())
                {
                    listBox1.Items.Add(customer.Name);
                }
            }
        }
        """;

    public const string MainFormDesignerContent = """
        namespace Sample.App.Forms;

        partial class MainForm
        {
            private System.ComponentModel.IContainer components = null;

            protected override void Dispose(bool disposing)
            {
                if (disposing && (components != null))
                {
                    components.Dispose();
                }

                base.Dispose(disposing);
            }

            private void InitializeComponent()
            {
                this.listBox1 = new System.Windows.Forms.ListBox();
                this.listBox1.Location = new System.Drawing.Point(12, 12);
                this.Controls.Add(this.listBox1);
                this.Text = "顧客一覧";
            }

            private System.Windows.Forms.ListBox listBox1;
        }
        """;

    public const string ProgramContent = """
        using Sample.App.Forms;
        using Sample.Core.Repositories;

        namespace Sample.App;

        internal static class Program
        {
            [STAThread]
            private static void Main()
            {
                ApplicationConfiguration.Initialize();
                var repository = new CustomerRepository("Server=.\\SQLEXPRESS;Database=SampleDb;Trusted_Connection=True;");
                Application.Run(new MainForm(repository));
            }
        }
        """;

    public const string SchemaSqlContent = """
        -- 顧客テーブル
        CREATE DATABASE SampleDb;
        GO
        USE SampleDb;
        GO
        CREATE TABLE dbo.t_customer
        (
            customer_id int IDENTITY(1,1) NOT NULL,
            name        nvarchar(100) NOT NULL,
            rank_code   int NOT NULL CONSTRAINT DF_t_customer_rank DEFAULT 0,
            CONSTRAINT PK_t_customer PRIMARY KEY (customer_id)
        );
        GO
        CREATE TABLE dbo.t_customer_memo
        (
            memo_id     int IDENTITY(1,1) NOT NULL,
            customer_id int NOT NULL,
            memo        nvarchar(400) NULL,
            CONSTRAINT PK_t_customer_memo PRIMARY KEY (memo_id),
            CONSTRAINT FK_memo_customer FOREIGN KEY (customer_id) REFERENCES dbo.t_customer (customer_id)
        );
        GO
        INSERT INTO dbo.t_customer (name) VALUES (N'テスト商事');
        GO
        """;

    public const string AppSettingsContent = """
        {
          "ConnectionStrings": {
            "Sample": "Server=.\\SQLEXPRESS;Database=SampleDb;Trusted_Connection=True;"
          }
        }
        """;

    public const string TestContent = """
        using Sample.Core.Models;

        namespace Sample.Tests;

        public class CustomerTests
        {
            [Fact]
            public void 既定の区分は Normal になる()
            {
                var customer = new Customer();
                Assert.Equal(CustomerRank.Normal, customer.Rank);
            }
        }
        """;

    public const string TestProjectContent = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <IsPackable>false</IsPackable>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
            <PackageReference Include="xunit" Version="2.9.3" />
          </ItemGroup>
          <ItemGroup>
            <ProjectReference Include="..\..\src\Sample.Core\Sample.Core.csproj" />
          </ItemGroup>
        </Project>
        """;

    /// <summary>典型構成の ScanResult を組み立てる。</summary>
    public static ScanResult BuildScanResult()
    {
        var scan = new ScanResult { RootPath = @"C:\work\Sample" };
        Add(scan, @"Sample.sln", SolutionContent);
        Add(scan, @"src\Sample.Core\Sample.Core.csproj", CoreProjectContent);
        Add(scan, @"src\Sample.Core\Models\Customer.cs", CustomerModelContent);
        Add(scan, @"src\Sample.Core\Repositories\CustomerRepository.cs", RepositoryContent);
        Add(scan, @"src\Sample.App\Sample.App.csproj", AppProjectContent);
        Add(scan, @"src\Sample.App\Program.cs", ProgramContent);
        Add(scan, @"src\Sample.App\Forms\MainForm.cs", MainFormContent);
        Add(scan, @"src\Sample.App\Forms\MainForm.Designer.cs", MainFormDesignerContent);
        Add(scan, @"src\Sample.App\Forms\MainForm.resx", "<root />");
        Add(scan, @"src\Sample.App\appsettings.json", AppSettingsContent);
        Add(scan, @"db\01_schema.sql", SchemaSqlContent);
        Add(scan, @"tests\Sample.Tests\Sample.Tests.csproj", TestProjectContent);
        Add(scan, @"tests\Sample.Tests\CustomerTests.cs", TestContent);
        return scan;
    }

    public static AnalysisResult BuildAnalysis(IReadOnlyList<GlossaryEntry>? glossary = null) =>
        new SolutionAnalyzer(glossary ?? BuildGlossary()).Analyze(BuildScanResult(), "Sample");

    /// <summary>用語集のテスト用データ（DB を使わずに検出処理を確かめる）。</summary>
    public static List<GlossaryEntry> BuildGlossary() =>
    [
        new()
        {
            Term = "ソリューション", Category = "VS操作", Description = "複数のプロジェクトをまとめる入れ物。",
            DetectToken = null,
        },
        new()
        {
            Term = "クラス", Category = "言語文法", Description = "データと処理をまとめた設計図。", DetectToken = "class ",
        },
        new()
        {
            Term = "列挙型", Category = "言語文法", Description = "決まった選択肢に名前を付けた型。", DetectToken = "enum ",
        },
        new()
        {
            Term = "using 宣言", Category = "言語文法", Description = "スコープを抜けるときに自動で Dispose される。",
            DetectToken = "using var",
        },
        new()
        {
            Term = "ADO.NET", Category = ".NET", Description = "データベースへ SQL を送る仕組み。",
            DetectToken = "SqlCommand",
        },
        new()
        {
            Term = "主キー", Category = "SQL", Description = "行を 1 つに特定するための列。", DetectToken = "PRIMARY KEY",
        },
        new()
        {
            Term = "存在しない文法", Category = "言語文法", Description = "検出されないことを確かめるための用語。",
            DetectToken = "zzz_not_present_zzz",
        },
    ];

    private static void Add(ScanResult scan, string relativePath, string content)
    {
        var extension = Path.GetExtension(relativePath).ToLowerInvariant();
        scan.Files.Add(new SourceFileRecord
        {
            RelativePath = relativePath,
            FileName = Path.GetFileName(relativePath),
            Extension = extension,
            Language = FileClassifier.DetectLanguage(extension),
            Content = content,
            LineCount = CodeMasker.SplitLines(content).Length,
            ByteSize = content.Length,
            Sha256 = SourceScanner.ComputeSha256(content),
        });
    }
}
