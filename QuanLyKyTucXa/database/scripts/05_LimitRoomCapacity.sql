-- Applies the room capacity ceiling to databases that already exist.
USE [QuanLyKTXDB];
GO
IF OBJECT_ID(N'dbo.Phong', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Phong WHERE SoChoToiDa NOT BETWEEN 1 AND 8)
        THROW 50010, N'Có phòng đang có sức chứa ngoài giới hạn 1-8. Hãy chỉnh các phòng đó trước khi chạy script.', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Phong') AND name = N'CK_Phong_SoChoToiDa')
        ALTER TABLE dbo.Phong DROP CONSTRAINT CK_Phong_SoChoToiDa;

    ALTER TABLE dbo.Phong ADD CONSTRAINT CK_Phong_SoChoToiDa CHECK (SoChoToiDa BETWEEN 1 AND 8);
END;
GO