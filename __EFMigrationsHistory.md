classDiagram
direction BT
class AspNetRoleClaims {
   nvarchar(450) RoleId
   nvarchar(max) ClaimType
   nvarchar(max) ClaimValue
   int Id
}
class AspNetRoles {
   nvarchar(256) Name
   nvarchar(256) NormalizedName
   nvarchar(max) ConcurrencyStamp
   nvarchar(450) Id
}
class AspNetUserClaims {
   nvarchar(450) UserId
   nvarchar(max) ClaimType
   nvarchar(max) ClaimValue
   int Id
}
class AspNetUserLogins {
   nvarchar(max) ProviderDisplayName
   nvarchar(450) UserId
   nvarchar(128) LoginProvider
   nvarchar(128) ProviderKey
}
class AspNetUserRoles {
   nvarchar(450) UserId
   nvarchar(450) RoleId
}
class AspNetUserTokens {
   nvarchar(max) Value
   nvarchar(450) UserId
   nvarchar(128) LoginProvider
   nvarchar(128) Name
}
class AspNetUsers {
   nvarchar(256) UserName
   nvarchar(256) NormalizedUserName
   nvarchar(256) Email
   nvarchar(256) NormalizedEmail
   bit EmailConfirmed
   nvarchar(max) PasswordHash
   nvarchar(max) SecurityStamp
   nvarchar(max) ConcurrencyStamp
   nvarchar(max) PhoneNumber
   bit PhoneNumberConfirmed
   bit TwoFactorEnabled
   datetimeoffset LockoutEnd
   bit LockoutEnabled
   int AccessFailedCount
   nvarchar(max) AccountStatus
   nvarchar(max) FirstName
   nvarchar(max) LastName
   nvarchar(450) Id
}
class AttendanceRecords {
   int EnrollmentId
   datetime2 Date
   nvarchar(20) Status
   nvarchar(250) Notes
   int Id
}
class ClassAnnouncements {
   int DanceClassId
   nvarchar(150) Title
   nvarchar(max) Message
   datetime2 DatePosted
   int ClassId
}
class CompetitionEntries {
   int CompetitionId
   int DanceClassId
   nvarchar(120) RoutineName
   int PerformanceOrder
   datetime2 BackstageCallTime
   datetime2 StageTime
   nvarchar(300) BackstageNotes
   int Id
}
class Competitions {
   nvarchar(120) Name
   nvarchar(50) EventFormat
   nvarchar(150) VenueName
   nvarchar(250) VenueAddress
   datetime2 StartDate
   datetime2 EndDate
   bit IsStudioAttending
   nvarchar(300) Notes
   int Id
}
class CostumeOrders {
   int DancerId
   int DanceClassId
   nvarchar(100) CostumeName
   nvarchar(max) VendorLink
   decimal(18,2) Price
   nvarchar(max) PaymentStatus
   nvarchar(max) OrderStatus
   datetime2 ExpectedDeliveryDate
   datetime2 HandedOutDate
   int Id
}
class DanceClasses {
   nvarchar(100) ClassName
   nvarchar(500) Description
   int MinimumAge
   int MaximumAge
   nvarchar(30) RequiredSkillLevel
   int Capacity
   nvarchar(15) DayOfWeek
   time StartTime
   time EndTime
   nvarchar(450) InstructorId
   decimal(18,2) MonthlyCost
   nvarchar(255) ImageUrl1
   nvarchar(255) ImageUrl2
   nvarchar(255) ImageUrl3
   int Id
}
class Dancers {
   int ParentProfileId
   nvarchar(50) FirstName
   nvarchar(50) LastName
   datetime2 DateOfBirth
   nvarchar(20) PhotoApprovalStatus
   nvarchar(max) ProfilePhotoPath
   nvarchar(30) SkillLevel
   nvarchar(10) AccountStatus
   nvarchar(200) MedicalAlerts
   nvarchar(max) UserId
   decimal(5,2) BustChest
   decimal(5,2) Girth
   decimal(5,2) Hips
   decimal(5,2) Inseam
   nvarchar(max) LeotardSize
   nvarchar(max) ShoeSize
   nvarchar(max) TopSize
   decimal(5,2) Waist
   nvarchar(max) Allergies
   bit CarriesInhaler
   nvarchar(max) MedicalNotes
   bit RequiresEpiPen
   int Id
}
class Enrollments {
   int DancerId
   int DanceClassId
   datetime2 EnrollmentDate
   nvarchar(20) Status
   int Id
}
class InstructorTimeLogs {
   nvarchar(450) InstructorId
   datetime2 Date
   decimal(18,2) Hours
   nvarchar(200) Description
   bit IsApproved
   int Id
}
class Invoices {
   nvarchar(450) UserId
   nvarchar(150) Description
   decimal(18,2) Amount
   datetime2 CreatedDate
   datetime2 DueDate
   nvarchar(50) Status
   int Id
}
class LedgerEntries {
   nvarchar(450) ParentId
   datetime2 TransactionDate
   nvarchar(100) Description
   decimal(18,2) Amount
   nvarchar(50) Category
   int Id
}
class LegalWaivers {
   int ParentProfileId
   nvarchar(100) WaiverType
   nvarchar(20) Season
   nvarchar(150) TypedSignature
   datetime2 SignedDate
   nvarchar(50) IPAddress
   int Id
}
class ParentProfiles {
   nvarchar(450) UserId
   nvarchar(50) FirstName
   nvarchar(50) LastName
   nvarchar(20) PrimaryPhone
   nvarchar(50) EmergencyContactName
   nvarchar(20) EmergencyContactPhone
   nvarchar(10) AccountStatus
   bit IsMilitaryOrFirstResponder
   int Id
}
class PrivateLessonBlocks {
   nvarchar(450) InstructorId
   datetime2 Date
   time StartTime
   time EndTime
   bit IsBooked
   nvarchar(100) StudentName
   int Id
}
class RehearsalVideos {
   nvarchar(100) Title
   nvarchar(500) Description
   nvarchar(300) VideoUrl
   bit IsLocalFile
   datetime2 UpLoadedAt
   int DanceClassId
   int RehearsalVideoId
}
class StudioEvents {
   nvarchar(100) Title
   nvarchar(500) Description
   nvarchar(50) EventType
   datetime2 StartTime
   datetime2 EndTime
   nvarchar(50) Room
   int Capacity
   nvarchar(450) InstructorId
   int Id
}
class StudioMessages {
   nvarchar(450) SenderId
   nvarchar(450) ReceiverId
   nvarchar(200) Subject
   nvarchar(2000) Body
   datetime2 SentAt
   bit IsRead
   int Id
}
class __EFMigrationsHistory {
   nvarchar(32) ProductVersion
   nvarchar(150) MigrationId
}

AspNetRoleClaims  -->  AspNetRoles : RoleId:Id
AspNetUserClaims  -->  AspNetUsers : UserId:Id
AspNetUserLogins  -->  AspNetUsers : UserId:Id
AspNetUserRoles  -->  AspNetRoles : RoleId:Id
AspNetUserRoles  -->  AspNetUsers : UserId:Id
AspNetUserTokens  -->  AspNetUsers : UserId:Id
AttendanceRecords  -->  Enrollments : EnrollmentId:Id
ClassAnnouncements  -->  DanceClasses : DanceClassId:Id
CompetitionEntries  -->  Competitions : CompetitionId:Id
CompetitionEntries  -->  DanceClasses : DanceClassId:Id
CostumeOrders  -->  DanceClasses : DanceClassId:Id
CostumeOrders  -->  Dancers : DancerId:Id
DanceClasses  -->  AspNetUsers : InstructorId:Id
Dancers  -->  ParentProfiles : ParentProfileId:Id
Enrollments  -->  DanceClasses : DanceClassId:Id
Enrollments  -->  Dancers : DancerId:Id
InstructorTimeLogs  -->  AspNetUsers : InstructorId:Id
Invoices  -->  AspNetUsers : UserId:Id
LedgerEntries  -->  AspNetUsers : ParentId:Id
LegalWaivers  -->  ParentProfiles : ParentProfileId:Id
ParentProfiles  -->  AspNetUsers : UserId:Id
PrivateLessonBlocks  -->  AspNetUsers : InstructorId:Id
RehearsalVideos  -->  DanceClasses : DanceClassId:Id
StudioEvents  -->  AspNetUsers : InstructorId:Id
StudioMessages  -->  AspNetUsers : ReceiverId:Id
StudioMessages  -->  AspNetUsers : SenderId:Id
