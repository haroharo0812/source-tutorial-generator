/* =====================================================================
   ソースコード解説手順書生成システム  スキーマ定義
   対象: SQL Server 2022 Express (localhost\SQLEXPRESS)
   実行: sqlcmd -S .\SQLEXPRESS -E -f 65001 -i db\01_schema.sql
   ※ このファイルは BOM 無し UTF-8 のため -f 65001 を必ず付ける
   ===================================================================== */
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF DB_ID('SourceTutorDb') IS NULL
BEGIN
    CREATE DATABASE SourceTutorDb;
END
GO

/* SQL Server Express は新しい DB を AUTO_CLOSE ON で作る。使っていない間に DB が閉じ、
   アプリを起動するたびに開き直して数秒遅れるので OFF にする（既にある DB にも効く） */
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'SourceTutorDb' AND is_auto_close_on = 1)
    ALTER DATABASE [SourceTutorDb] SET AUTO_CLOSE OFF;
GO

ALTER DATABASE SourceTutorDb SET RECOVERY SIMPLE;
GO

USE SourceTutorDb;
GO

/* ---------------------------------------------------------------
   マスタ
   --------------------------------------------------------------- */

IF OBJECT_ID('dbo.m_setting') IS NULL
BEGIN
    CREATE TABLE dbo.m_setting
    (
        setting_key   nvarchar(100)  NOT NULL,
        setting_value nvarchar(1000) NULL,
        description   nvarchar(400)  NULL,
        updated_at    datetime2(0)   NOT NULL CONSTRAINT DF_m_setting_updated DEFAULT SYSDATETIME(),
        CONSTRAINT PK_m_setting PRIMARY KEY (setting_key)
    );
END
GO

/* 拡張子・役割から「Visual Studio でどの項目テンプレートを選ぶか」を引く表 */
IF OBJECT_ID('dbo.m_item_template') IS NULL
BEGIN
    CREATE TABLE dbo.m_item_template
    (
        item_template_id int IDENTITY(1,1) NOT NULL,
        match_kind       nvarchar(20)  NOT NULL,
        match_value      nvarchar(120) NOT NULL,
        language         nvarchar(30)  NOT NULL,
        template_name    nvarchar(120) NOT NULL,
        dialog_path      nvarchar(300) NOT NULL,
        priority         int           NOT NULL CONSTRAINT DF_m_item_template_pri DEFAULT 100,
        remarks          nvarchar(600) NULL,
        CONSTRAINT PK_m_item_template PRIMARY KEY (item_template_id)
    );
    CREATE INDEX IX_m_item_template_match ON dbo.m_item_template (match_kind, match_value);
END
GO

/* 初心者向け用語集のマスタ。手順書生成時に本文へ差し込む */
IF OBJECT_ID('dbo.m_glossary') IS NULL
BEGIN
    CREATE TABLE dbo.m_glossary
    (
        glossary_id  int IDENTITY(1,1) NOT NULL,
        term         nvarchar(120)  NOT NULL,
        reading      nvarchar(120)  NULL,
        category     nvarchar(40)   NOT NULL,
        description  nvarchar(1200) NOT NULL,
        detect_token nvarchar(120)  NULL,
        CONSTRAINT PK_m_glossary PRIMARY KEY (glossary_id),
        CONSTRAINT UQ_m_glossary_term UNIQUE (term)
    );
    CREATE INDEX IX_m_glossary_token ON dbo.m_glossary (detect_token);
END
GO

/* ---------------------------------------------------------------
   取り込んだソースコード
   --------------------------------------------------------------- */

IF OBJECT_ID('dbo.t_project') IS NULL
BEGIN
    CREATE TABLE dbo.t_project
    (
        project_id     int IDENTITY(1,1) NOT NULL,
        project_name   nvarchar(200)  NOT NULL,
        root_path      nvarchar(1000) NOT NULL,
        note           nvarchar(1000) NULL,
        detected_kind  nvarchar(300)  NULL,
        file_count     int            NOT NULL CONSTRAINT DF_t_project_fc DEFAULT 0,
        total_lines    int            NOT NULL CONSTRAINT DF_t_project_tl DEFAULT 0,
        total_bytes    bigint         NOT NULL CONSTRAINT DF_t_project_tb DEFAULT 0,
        scanned_at     datetime2(0)   NOT NULL CONSTRAINT DF_t_project_sa DEFAULT SYSDATETIME(),
        created_at     datetime2(0)   NOT NULL CONSTRAINT DF_t_project_ca DEFAULT SYSDATETIME(),
        CONSTRAINT PK_t_project PRIMARY KEY (project_id)
    );
    CREATE INDEX IX_t_project_name ON dbo.t_project (project_name);
END
GO

IF OBJECT_ID('dbo.t_source_file') IS NULL
BEGIN
    CREATE TABLE dbo.t_source_file
    (
        source_file_id   int IDENTITY(1,1) NOT NULL,
        project_id       int            NOT NULL,
        relative_path    nvarchar(800)  NOT NULL,
        file_name        nvarchar(400)  NOT NULL,
        extension        nvarchar(40)   NOT NULL,
        language         nvarchar(30)   NOT NULL,
        file_role        nvarchar(40)   NOT NULL,
        is_ide_generated bit            NOT NULL CONSTRAINT DF_t_source_file_ide DEFAULT 0,
        ide_reason       nvarchar(400)  NULL,
        owning_project   nvarchar(400)  NULL,
        line_count       int            NOT NULL CONSTRAINT DF_t_source_file_lc DEFAULT 0,
        byte_size        bigint         NOT NULL CONSTRAINT DF_t_source_file_bs DEFAULT 0,
        sha256           char(64)       NULL,
        content          nvarchar(max)  NULL,
        teach_order      int            NOT NULL CONSTRAINT DF_t_source_file_to DEFAULT 0,
        layer            nvarchar(40)   NULL,
        summary          nvarchar(1000) NULL,
        registered_at    datetime2(0)   NOT NULL CONSTRAINT DF_t_source_file_ra DEFAULT SYSDATETIME(),
        CONSTRAINT PK_t_source_file PRIMARY KEY (source_file_id),
        CONSTRAINT FK_t_source_file_project FOREIGN KEY (project_id)
            REFERENCES dbo.t_project (project_id) ON DELETE CASCADE,
        CONSTRAINT UQ_t_source_file_path UNIQUE (project_id, relative_path)
    );
    CREATE INDEX IX_t_source_file_role  ON dbo.t_source_file (project_id, file_role);
    CREATE INDEX IX_t_source_file_order ON dbo.t_source_file (project_id, teach_order);
END
GO

IF OBJECT_ID('dbo.t_code_element') IS NULL
BEGIN
    CREATE TABLE dbo.t_code_element
    (
        code_element_id int IDENTITY(1,1) NOT NULL,
        source_file_id  int            NOT NULL,
        parent_id       int            NULL,
        element_kind    nvarchar(30)   NOT NULL,
        element_name    nvarchar(300)  NOT NULL,
        signature       nvarchar(1000) NULL,
        modifiers       nvarchar(200)  NULL,
        base_types      nvarchar(400)  NULL,
        start_line      int            NOT NULL CONSTRAINT DF_t_code_element_sl DEFAULT 0,
        end_line        int            NOT NULL CONSTRAINT DF_t_code_element_el DEFAULT 0,
        depth           int            NOT NULL CONSTRAINT DF_t_code_element_dp DEFAULT 0,
        doc_comment     nvarchar(2000) NULL,
        explanation     nvarchar(max)  NULL,
        CONSTRAINT PK_t_code_element PRIMARY KEY (code_element_id),
        CONSTRAINT FK_t_code_element_file FOREIGN KEY (source_file_id)
            REFERENCES dbo.t_source_file (source_file_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_code_element_file ON dbo.t_code_element (source_file_id, start_line);
    CREATE INDEX IX_t_code_element_name ON dbo.t_code_element (element_name);
END
GO

IF OBJECT_ID('dbo.t_file_dependency') IS NULL
BEGIN
    CREATE TABLE dbo.t_file_dependency
    (
        file_dependency_id int IDENTITY(1,1) NOT NULL,
        project_id         int           NOT NULL,
        from_file_id       int           NOT NULL,
        to_file_id         int           NULL,
        dependency_kind    nvarchar(30)  NOT NULL,
        detail             nvarchar(400) NULL,
        CONSTRAINT PK_t_file_dependency PRIMARY KEY (file_dependency_id),
        CONSTRAINT FK_t_file_dependency_project FOREIGN KEY (project_id)
            REFERENCES dbo.t_project (project_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_file_dependency_from ON dbo.t_file_dependency (from_file_id);
    CREATE INDEX IX_t_file_dependency_to   ON dbo.t_file_dependency (to_file_id);
END
GO

IF OBJECT_ID('dbo.t_project_package') IS NULL
BEGIN
    CREATE TABLE dbo.t_project_package
    (
        project_package_id int IDENTITY(1,1) NOT NULL,
        project_id         int           NOT NULL,
        owning_project     nvarchar(400) NOT NULL,
        package_id         nvarchar(200) NOT NULL,
        package_version    nvarchar(60)  NULL,
        purpose            nvarchar(600) NULL,
        CONSTRAINT PK_t_project_package PRIMARY KEY (project_package_id),
        CONSTRAINT FK_t_project_package_project FOREIGN KEY (project_id)
            REFERENCES dbo.t_project (project_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_project_package ON dbo.t_project_package (project_id, owning_project);
END
GO

/* ---------------------------------------------------------------
   生成した手順書
   --------------------------------------------------------------- */

IF OBJECT_ID('dbo.t_tutorial') IS NULL
BEGIN
    CREATE TABLE dbo.t_tutorial
    (
        tutorial_id   int IDENTITY(1,1) NOT NULL,
        project_id    int           NOT NULL,
        title         nvarchar(500) NOT NULL,
        subtitle      nvarchar(600) NULL,
        options_json  nvarchar(max) NULL,
        step_count    int           NOT NULL CONSTRAINT DF_t_tutorial_sc DEFAULT 0,
        chapter_count int           NOT NULL CONSTRAINT DF_t_tutorial_cc DEFAULT 0,
        generated_at  datetime2(0)  NOT NULL CONSTRAINT DF_t_tutorial_ga DEFAULT SYSDATETIME(),
        CONSTRAINT PK_t_tutorial PRIMARY KEY (tutorial_id),
        CONSTRAINT FK_t_tutorial_project FOREIGN KEY (project_id)
            REFERENCES dbo.t_project (project_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_tutorial_project ON dbo.t_tutorial (project_id, generated_at DESC);
END
GO

IF OBJECT_ID('dbo.t_tutorial_step') IS NULL
BEGIN
    CREATE TABLE dbo.t_tutorial_step
    (
        tutorial_step_id int IDENTITY(1,1) NOT NULL,
        tutorial_id      int            NOT NULL,
        chapter_no       int            NOT NULL,
        chapter_title    nvarchar(500)  NOT NULL,
        step_no          int            NOT NULL,
        step_label       nvarchar(40)   NOT NULL,
        title            nvarchar(400)  NOT NULL,
        step_kind        nvarchar(40)   NOT NULL,
        target_path      nvarchar(1000) NULL,
        source_file_id   int            NULL,
        is_ide_generated bit            NOT NULL CONSTRAINT DF_t_tutorial_step_ide DEFAULT 0,
        goal             nvarchar(1000) NULL,
        operations_title nvarchar(60)   NULL,
        ide_operation    nvarchar(max)  NULL,
        body             nvarchar(max)  NULL,
        code_block       nvarchar(max)  NULL,
        code_language    nvarchar(30)   NULL,
        explanation      nvarchar(max)  NULL,
        check_point      nvarchar(max)  NULL,
        pitfalls         nvarchar(max)  NULL,
        CONSTRAINT PK_t_tutorial_step PRIMARY KEY (tutorial_step_id),
        CONSTRAINT FK_t_tutorial_step_tutorial FOREIGN KEY (tutorial_id)
            REFERENCES dbo.t_tutorial (tutorial_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_tutorial_step_order ON dbo.t_tutorial_step (tutorial_id, step_no);
END
GO

IF OBJECT_ID('dbo.t_tutorial_term') IS NULL
BEGIN
    CREATE TABLE dbo.t_tutorial_term
    (
        tutorial_term_id int IDENTITY(1,1) NOT NULL,
        tutorial_id      int            NOT NULL,
        term             nvarchar(120)  NOT NULL,
        category         nvarchar(40)   NOT NULL,
        description      nvarchar(1200) NOT NULL,
        CONSTRAINT PK_t_tutorial_term PRIMARY KEY (tutorial_term_id),
        CONSTRAINT FK_t_tutorial_term_tutorial FOREIGN KEY (tutorial_id)
            REFERENCES dbo.t_tutorial (tutorial_id) ON DELETE CASCADE
    );
    CREATE INDEX IX_t_tutorial_term ON dbo.t_tutorial_term (tutorial_id, term);
END
GO

IF OBJECT_ID('dbo.t_scan_log') IS NULL
BEGIN
    CREATE TABLE dbo.t_scan_log
    (
        scan_log_id int IDENTITY(1,1) NOT NULL,
        project_id  int            NULL,
        logged_at   datetime2(0)   NOT NULL CONSTRAINT DF_t_scan_log_at DEFAULT SYSDATETIME(),
        log_level   nvarchar(20)   NOT NULL,
        category    nvarchar(60)   NOT NULL,
        message     nvarchar(2000) NOT NULL,
        CONSTRAINT PK_t_scan_log PRIMARY KEY (scan_log_id)
    );
    CREATE INDEX IX_t_scan_log_at ON dbo.t_scan_log (logged_at DESC);
END
GO

/* ---------------------------------------------------------------
   C# 言語定義（Microsoft 公式から取得して更新する）
   --------------------------------------------------------------- */

/* 取得元。URL を変えたいときはこの表を直す */
IF OBJECT_ID('dbo.m_definition_source') IS NULL
BEGIN
    CREATE TABLE dbo.m_definition_source
    (
        source_key          nvarchar(40)   NOT NULL,
        title               nvarchar(200)  NOT NULL,
        url                 nvarchar(600)  NOT NULL,
        source_kind         nvarchar(30)   NOT NULL,
        is_enabled          bit            NOT NULL CONSTRAINT DF_m_definition_source_en DEFAULT 1,
        remarks             nvarchar(600)  NULL,
        last_fetched_at     datetime2(0)   NULL,
        last_status         nvarchar(200)  NULL,
        last_content_hash   char(64)       NULL,
        document_updated_on nvarchar(40)   NULL,
        CONSTRAINT PK_m_definition_source PRIMARY KEY (source_key)
    );
END
GO

/* キーワードと演算子 */
IF OBJECT_ID('dbo.m_language_keyword') IS NULL
BEGIN
    CREATE TABLE dbo.m_language_keyword
    (
        language_keyword_id int IDENTITY(1,1) NOT NULL,
        keyword             nvarchar(80)   NOT NULL,
        category            nvarchar(30)   NOT NULL,
        detail              nvarchar(200)  NULL,
        doc_url             nvarchar(600)  NULL,
        source_key          nvarchar(40)   NOT NULL,
        updated_at          datetime2(0)   NOT NULL CONSTRAINT DF_m_language_keyword_ua DEFAULT SYSDATETIME(),
        CONSTRAINT PK_m_language_keyword PRIMARY KEY (language_keyword_id),
        CONSTRAINT UQ_m_language_keyword UNIQUE (category, keyword)
    );
    CREATE INDEX IX_m_language_keyword_name ON dbo.m_language_keyword (keyword);
END
GO

/* 言語バージョンごとの追加機能 */
IF OBJECT_ID('dbo.m_language_feature') IS NULL
BEGIN
    CREATE TABLE dbo.m_language_feature
    (
        language_feature_id int IDENTITY(1,1) NOT NULL,
        version             nvarchar(20)   NOT NULL,
        version_label       nvarchar(200)  NULL,
        feature_name        nvarchar(300)  NOT NULL,
        description         nvarchar(1200) NULL,
        doc_url             nvarchar(600)  NULL,
        keywords            nvarchar(400)  NULL,
        source_key          nvarchar(40)   NOT NULL,
        updated_at          datetime2(0)   NOT NULL CONSTRAINT DF_m_language_feature_ua DEFAULT SYSDATETIME(),
        CONSTRAINT PK_m_language_feature PRIMARY KEY (language_feature_id),
        CONSTRAINT UQ_m_language_feature UNIQUE (version, feature_name)
    );
    CREATE INDEX IX_m_language_feature_version ON dbo.m_language_feature (version);
END
GO

/* 更新の履歴（いつ・どこから・何件変わったか） */
IF OBJECT_ID('dbo.t_definition_update_log') IS NULL
BEGIN
    CREATE TABLE dbo.t_definition_update_log
    (
        definition_update_log_id int IDENTITY(1,1) NOT NULL,
        updated_at    datetime2(0)   NOT NULL CONSTRAINT DF_t_definition_update_log_ua DEFAULT SYSDATETIME(),
        source_key    nvarchar(40)   NOT NULL,
        added_count   int            NOT NULL CONSTRAINT DF_t_definition_update_log_ac DEFAULT 0,
        changed_count int            NOT NULL CONSTRAINT DF_t_definition_update_log_cc DEFAULT 0,
        removed_count int            NOT NULL CONSTRAINT DF_t_definition_update_log_rc DEFAULT 0,
        message       nvarchar(1000) NULL,
        CONSTRAINT PK_t_definition_update_log PRIMARY KEY (definition_update_log_id)
    );
    CREATE INDEX IX_t_definition_update_log_at ON dbo.t_definition_update_log (updated_at DESC);
END
GO

/* ---------------------------------------------------------------
   既存データベースの列幅そろえ
   ---------------------------------------------------------------
   先に作った環境でも同じ幅になるように、狭いままの列だけを広げる。
   何度実行しても、すでに広ければ何もしない。
   （読み込む対象によっては、種別やパスが当初の想定より長くなるため）
   --------------------------------------------------------------- */

/* キーワードごとの「導入バージョン」は公式から正確に取れないため持たない（誤った版が入るのを避ける） */
IF COL_LENGTH('dbo.m_language_keyword', 'introduced_version') IS NOT NULL
BEGIN
    ALTER TABLE dbo.m_language_keyword DROP COLUMN introduced_version;
END
GO

/* max_length はバイト数。nvarchar は 1 文字 2 バイトなので「文字数 × 2」と比べる */
IF COL_LENGTH('dbo.t_project', 'detected_kind') < 600
BEGIN
    ALTER TABLE dbo.t_project ALTER COLUMN detected_kind nvarchar(300) NULL;
END
GO

IF COL_LENGTH('dbo.t_project', 'root_path') < 2000
BEGIN
    ALTER TABLE dbo.t_project ALTER COLUMN root_path nvarchar(1000) NOT NULL;
END
GO

/* relative_path は UNIQUE 制約に含まれるので、いったん外してから広げる */
IF COL_LENGTH('dbo.t_source_file', 'relative_path') < 1600
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_t_source_file_path')
    BEGIN
        ALTER TABLE dbo.t_source_file DROP CONSTRAINT UQ_t_source_file_path;
    END

    ALTER TABLE dbo.t_source_file ALTER COLUMN relative_path nvarchar(800) NOT NULL;

    ALTER TABLE dbo.t_source_file
        ADD CONSTRAINT UQ_t_source_file_path UNIQUE (project_id, relative_path);
END
GO

IF COL_LENGTH('dbo.t_source_file', 'file_name') < 800
BEGIN
    ALTER TABLE dbo.t_source_file ALTER COLUMN file_name nvarchar(400) NOT NULL;
END
GO

IF COL_LENGTH('dbo.t_source_file', 'owning_project') < 800
BEGIN
    ALTER TABLE dbo.t_source_file ALTER COLUMN owning_project nvarchar(400) NULL;
END
GO

IF COL_LENGTH('dbo.t_project_package', 'owning_project') < 800
BEGIN
    ALTER TABLE dbo.t_project_package ALTER COLUMN owning_project nvarchar(400) NOT NULL;
END
GO

IF COL_LENGTH('dbo.t_tutorial', 'title') < 1000
BEGIN
    ALTER TABLE dbo.t_tutorial ALTER COLUMN title nvarchar(500) NOT NULL;
END
GO

IF COL_LENGTH('dbo.t_tutorial', 'subtitle') < 1200
BEGIN
    ALTER TABLE dbo.t_tutorial ALTER COLUMN subtitle nvarchar(600) NULL;
END
GO

IF COL_LENGTH('dbo.t_tutorial_step', 'chapter_title') < 1000
BEGIN
    ALTER TABLE dbo.t_tutorial_step ALTER COLUMN chapter_title nvarchar(500) NOT NULL;
END
GO

IF COL_LENGTH('dbo.t_tutorial_step', 'target_path') < 2000
BEGIN
    ALTER TABLE dbo.t_tutorial_step ALTER COLUMN target_path nvarchar(1000) NULL;
END
GO

/* ---------------------------------------------------------------
   言語定義を C# 以外（JavaScript / Node.js / React / Vue）にも広げる
   ---------------------------------------------------------------
   同じ語が言語をまたいで存在する（class は C# にも JavaScript にもある）ので、
   キーワードと機能は「どの技術のものか（tech）」まで含めて一意にする。
   既存の行はすべて C# として扱う。
   UNIQUE 制約に列を足すときは、制約を DROP → 列を追加 → 制約を作り直す。
   --------------------------------------------------------------- */

IF COL_LENGTH('dbo.m_definition_source', 'tech') IS NULL
BEGIN
    ALTER TABLE dbo.m_definition_source
        ADD tech nvarchar(20) NOT NULL CONSTRAINT DF_m_definition_source_tech DEFAULT N'CSharp';
END
GO

IF COL_LENGTH('dbo.m_language_keyword', 'tech') IS NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_m_language_keyword')
        ALTER TABLE dbo.m_language_keyword DROP CONSTRAINT UQ_m_language_keyword;

    ALTER TABLE dbo.m_language_keyword
        ADD tech nvarchar(20) NOT NULL CONSTRAINT DF_m_language_keyword_tech DEFAULT N'CSharp';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_m_language_keyword')
BEGIN
    ALTER TABLE dbo.m_language_keyword
        ADD CONSTRAINT UQ_m_language_keyword UNIQUE (tech, category, keyword);
END
GO

IF COL_LENGTH('dbo.m_language_feature', 'tech') IS NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_m_language_feature')
        ALTER TABLE dbo.m_language_feature DROP CONSTRAINT UQ_m_language_feature;

    ALTER TABLE dbo.m_language_feature
        ADD tech nvarchar(20) NOT NULL CONSTRAINT DF_m_language_feature_tech DEFAULT N'CSharp';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'UQ_m_language_feature')
BEGIN
    ALTER TABLE dbo.m_language_feature
        ADD CONSTRAINT UQ_m_language_feature UNIQUE (tech, version, feature_name);
END
GO

/* 手順の操作欄の見出し（Visual Studio / ターミナル）を手順ごとに持つ */
IF COL_LENGTH('dbo.t_tutorial_step', 'operations_title') IS NULL
BEGIN
    ALTER TABLE dbo.t_tutorial_step ADD operations_title nvarchar(60) NULL;
END
GO

PRINT 'SourceTutorDb schema ready.';
GO
