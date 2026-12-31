CREATE TABLE dbo.MAG
(
    mag_Symbol varchar(3)    NOT NULL CONSTRAINT PK_MAG PRIMARY KEY,
    mag_Nazwa  nvarchar(100) NOT NULL
);

CREATE TABLE dbo.TW_KART
(
    tw_Symbol    varchar(20)   NOT NULL CONSTRAINT PK_TW_KART PRIMARY KEY,
    tw_Nazwa     nvarchar(100) NOT NULL,
    tw_CenaN      decimal(18, 2) NOT NULL,
    tw_StawkaVat char(1)       NOT NULL
);

CREATE TABLE dbo.MAG_STAN
(
    st_TwSymbol  varchar(20)    NOT NULL,
    st_MagSymbol varchar(3)     NOT NULL,
    st_Ilosc     decimal(18, 3) NOT NULL,
    CONSTRAINT PK_MAG_STAN PRIMARY KEY (st_TwSymbol, st_MagSymbol)
);

CREATE TABLE dbo.ZAM_NAG
(
    zn_Id     int IDENTITY (1, 1) NOT NULL CONSTRAINT PK_ZAM_NAG PRIMARY KEY,
    zn_Numer  varchar(30)         NOT NULL CONSTRAINT UQ_ZAM_NAG_zn_Numer UNIQUE,
    zn_Data   datetime2(3)        NOT NULL,
    zn_Status char(1)             NOT NULL
);

CREATE TABLE dbo.ZAM_POZ
(
    zp_ZnId      int            NOT NULL,
    zp_Lp        int            NOT NULL,
    zp_TwSymbol  varchar(20)    NOT NULL,
    zp_Ilosc     decimal(18, 3) NOT NULL,
    zp_Cena      decimal(18, 2) NOT NULL,
    zp_StawkaVat char(1)        NOT NULL,
    CONSTRAINT PK_ZAM_POZ PRIMARY KEY (zp_ZnId, zp_Lp)
);
