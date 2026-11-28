CREATE TABLE "Users" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "Email" varchar(256) NOT NULL UNIQUE,
    "Name" varchar(100) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL
);

CREATE TABLE "Workspaces" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "Name" varchar(100) NOT NULL,
    "OwnerId" uuid NOT NULL REFERENCES "Users" ("Id"),
    "CreatedAt" timestamp with time zone NOT NULL
);
