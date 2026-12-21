$ErrorActionPreference = 'Stop'
$out = Join-Path (Get-Location) 'docs\FR2_Postman_Test_Data.xlsx'
$excel = New-Object -ComObject Excel.Application
$excel.Visible = $false
$book = $excel.Workbooks.Add()
function Add-Sheet($name, $headers, $rows) {
  $sheet = $book.Worksheets.Add(); $sheet.Name = $name
  $data = New-Object 'object[,]' ($rows.Count + 1), $headers.Count
  for ($c=0; $c -lt $headers.Count; $c++) { $data[0,$c] = $headers[$c] }
  for ($r=0; $r -lt $rows.Count; $r++) { for ($c=0; $c -lt $headers.Count; $c++) { $data[($r + 1),$c] = [string]$rows[$r][$c] } }
  $range = $sheet.Range($sheet.Cells.Item(1,1), $sheet.Cells.Item($rows.Count+1,$headers.Count))
  $range.Value2 = $data
  # Formatting is intentionally minimal for reliable unattended Excel automation.
}
Add-Sheet 'Environment' @('Variable','Value','Notes') @(
  @('baseUrl','https://localhost:7069','Use http://localhost:5160 if needed'),
  @('adminEmail','admin@hotel.test','Seeded Admin'), @('managerEmail','manager@hotel.test','Seeded Manager'),
  @('staffPassword','Staff@123','Seeded development password'), @('token','','Save token from POST /api/sessions'))
Add-Sheet 'Seeded Room Types' @('Name','MaxGuests','BasePrice','IsActive','Lookup') @(
  @('Standard',2,500000,$true,'GET /api/admin/room-types'), @('Deluxe',3,850000,$true,'GET /api/admin/room-types'), @('Suite',4,1500000,$true,'GET /api/admin/room-types'), @('Retired',2,100000,$false,'GET /api/admin/room-types?isActive=false'))
Add-Sheet 'Seeded Rooms' @('RoomNumber','Floor','RoomType','Status','Testing use') @(
  @('101',1,'Standard','Available','Referenced by confirmed booking'), @('102',1,'Standard','Available','Referenced by cancelled booking'), @('103',1,'Standard','Maintenance','Status test'), @('201',2,'Deluxe','Available','Referenced by checked-out booking'), @('202',2,'Deluxe','Available','Available'), @('301',3,'Suite','Occupied','Occupied-room guard'))
Add-Sheet 'Seeded Services' @('Name','Description','UnitPrice','Active','Testing use') @(
  @('Breakfast','Daily breakfast',150000,$true,'Has ServiceUsage'), @('Airport transfer','One-way airport transfer',300000,$true,'Active'), @('Laundry','Laundry service',100000,$true,'Has ServiceUsage'), @('Minibar','Minibar items',80000,$true,'Has ServiceUsage'), @('Late checkout','Late checkout fee',250000,$true,'Active'))
$apiRows = @(
  @('Auth','POST','/api/sessions','Login','{"identifier":"admin@hotel.test","password":"Staff@123"}','201; save token'),
  @('FR2.1','GET','/api/admin/room-types','List room types','','200 Admin/Manager'), @('FR2.1','POST','/api/admin/room-types','Create room type','{"name":"Postman Room Type","description":"Created from Postman","amenities":["Wi-Fi","Air conditioning"],"imageUrl":null,"maxGuests":2,"basePrice":600000}','201/200'), @('FR2.1','PATCH','/api/admin/room-types/{id}/status','Activate/deactivate','{"isActive":false}','200'), @('FR2.1','DELETE','/api/admin/room-types/{id}','Delete unused type','','200; used type=409'),
  @('FR2.2','GET','/api/admin/rooms?floor=1','Filter rooms','','200'), @('FR2.2','POST','/api/admin/rooms','Create room','{"roomNumber":"999","floor":9,"roomTypeId":"{activeRoomTypeId}"}','201/200'), @('FR2.2','PATCH','/api/admin/rooms/{id}/status','Maintenance/available','{"status":"Maintenance"}','200'), @('FR2.2','PATCH','/api/admin/rooms/{id}/active','Activate/deactivate','{"isActive":false}','200'), @('FR2.2','DELETE','/api/admin/rooms/{id}','Delete unused room','','200; used room=409'),
  @('FR2.3','GET','/api/admin/services?isActive=true','List services','','200'), @('FR2.3','GET','/api/services','Public active services','','200; active only'), @('FR2.3','POST','/api/admin/services','Create service','{"name":"Postman Spa","description":"Created from Postman","unitPrice":200000}','201/200'), @('FR2.3','PATCH','/api/admin/services/{id}/status','Activate/deactivate','{"isActive":false}','200'), @('FR2.3','DELETE','/api/admin/services/{id}','Delete unused service','','200; used service=409'),
  @('FR2.4','GET','/api/admin/staff','List staff','','200 Admin only'), @('FR2.4','POST','/api/admin/staff','Create staff','{"fullName":"Postman Receptionist","email":"postman.receptionist@hotel.test","phone":"0900000099","role":"LeTan"}','200; save temporary password'), @('FR2.4','PUT','/api/admin/staff/{id}/role','Change role','{"role":"KeToan"}','200; old token invalid'), @('FR2.4','POST','/api/admin/staff/{id}/reset-password','Reset password','','200; save temporary password'), @('FR2.4','PATCH','/api/admin/staff/{id}/status','Activate/deactivate','{"isActive":false}','200'), @('FR2.4','DELETE','/api/admin/staff/{id}','Delete unused staff','','200; referenced staff=409'))
Add-Sheet 'FR2 API List' @('Feature','Method','Endpoint','Purpose','Body','Expected') $apiRows
Add-Sheet 'Authorization Checks' @('Request','Token','Expected') @(
  @('Any /api/admin/* endpoint','None','401 Unauthorized'), @('GET /api/admin/room-types','letan@hotel.test token','403 Forbidden'), @('GET /api/admin/room-types','manager@hotel.test token','200 OK'), @('GET /api/admin/staff','manager@hotel.test token','403 Forbidden'), @('GET /api/admin/staff','admin@hotel.test token','200 OK'))
$book.Worksheets.Item(1).Delete()
$book.SaveAs($out,51); $book.Close($true); $excel.Quit(); [System.Runtime.InteropServices.Marshal]::ReleaseComObject($excel) | Out-Null
Write-Output $out
