param([string]$BaseUrl = 'http://localhost:5050')
# API yanıtlarını, eski yolların kapalı olduğunu ve tarayıcı erişimini kontrol eder.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$client.BaseAddress = [Uri]$BaseUrl
$script:checks = 0

function Assert($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
    Write-Output "PASS: $message"
}

function Send([string]$method, [string]$path, $body = $null, [int]$expected = 200, [string]$origin = '') {
    $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $path)
    if ($null -ne $body) {
        $json = ConvertTo-Json -InputObject $body -Depth 10 -Compress
        $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
    }
    if ($origin) { $request.Headers.Add('Origin', $origin) }
    if ($method -eq 'OPTIONS') {
        $request.Headers.Add('Access-Control-Request-Method', 'PUT')
        $request.Headers.Add('Access-Control-Request-Headers', 'content-type')
    }
    $response = $client.SendAsync($request).GetAwaiter().GetResult()
    $raw = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    if ([int]$response.StatusCode -ne $expected) { throw "$method $path expected $expected, got $([int]$response.StatusCode): $raw" }
    $script:checks++
    Write-Host "PASS: $method $path -> $expected"
    $data = if ($raw -and $response.Content.Headers.ContentType.MediaType -match 'json') { ConvertFrom-Json $raw } else { $raw }
    $result = [pscustomobject]@{ Data = $data; Raw = $raw; Headers = $response.Headers.ToString() }
    $response.Dispose()
    $request.Dispose()
    return $result
}

try {
    $zone = try { [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Istanbul') } catch { [TimeZoneInfo]::FindSystemTimeZoneById('Turkey Standard Time') }
    $today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone).ToString('yyyy-MM-dd')
    $period = $today.Substring(0, 7)
    $summary = (Send GET '/api/dashboard/getDashboardSummary').Data
    Assert ($summary.rooms -eq 3 -and $summary.members -eq 12 -and $summary.trainers -eq 4) 'Initial summary is 3 / 12 / 4 (run against a fresh server)'
    $todayRows = (Send GET '/api/sessions/getTodaySessions').Data
    Assert ($todayRows.Count -eq 2) 'Today excludes yesterday and tomorrow'
    Assert ($todayRows[0].id -eq 1 -and $todayRows[0].time -eq '17.00' -and $todayRows[0].lesson -eq 'Reformer' -and $todayRows[0].room -eq 'Salon 1' -and $todayRows[0].trainer -eq 'Ece') 'React table contract'
    Assert ((@($todayRows[0].PSObject.Properties.Name | Sort-Object) -join ',') -eq 'id,lesson,room,time,trainer') 'Today DTO has exactly the five contracted fields'
    Assert ((Send GET '/api/rooms/getRooms').Data.Count -eq $summary.rooms) 'Rooms and summary share data'
    Assert ((Send GET '/api/trainers/getTrainers').Data.Count -eq $summary.trainers) 'Trainers and summary share data'
    Assert ((Send GET '/api/lesson-types/getLessonTypes').Data.Count -eq 3) 'Lesson options available'
    Assert ((Send GET '/api/members/getMembers').Data.Count -eq $summary.members) 'Members and summary share data'

    $sessionBody = @{ date = $today; time = '09.30'; lessonTypeId = 3; roomId = 3; trainerId = 4 }
    $createdResponse = Send POST '/api/sessions/createSession' $sessionBody 201
    $sessionId = $createdResponse.Data.id
    Assert ($createdResponse.Headers -match "/api/sessions/getSessionById/$sessionId") 'Session Created response has Location'
    Assert ((Send GET "/api/sessions/getSessionById/$sessionId").Data.lesson -eq 'Yoga') 'Created session is readable with lesson name'
    $sessionBody.time = '11.45'; $sessionBody.roomId = 2; $sessionBody.trainerId = 1
    $null = Send PUT "/api/sessions/updateSession/$sessionId" $sessionBody
    $sessions = (Send GET "/api/sessions/getSessions?date=$today&roomId=2").Data
    $updated = $sessions | Where-Object id -eq $sessionId
    Assert ($updated.time -eq '11.45' -and $updated.room -eq 'Salon 2' -and $updated.trainer -eq 'Ece') 'Updated session is returned by combined filters with names'
    Assert (@((Send GET '/api/sessions/getTodaySessions').Data | Where-Object id -eq $sessionId).Count -eq 1) 'Created session appears in today table'
    Assert ((Send GET '/api/sessions/getSessions?date=2000-01-01').Data.Count -eq 0) 'Empty date filter'

    $memberResponse = Send POST '/api/members/createMember' @{ name = 'Test Uyesi' } 201
    $memberId = $memberResponse.Data.id
    Assert ($memberResponse.Headers -match "/api/members/getMemberById/$memberId") 'Member Created response has Location'
    Assert ((Send GET "/api/members/getMemberById/$memberId").Data.name -eq 'Test Uyesi') 'Created member is readable'
    $null = Send PUT "/api/members/updateMember/$memberId" @{ name = 'Guncel Uye' }
    Assert (((Send GET '/api/members/getMembers').Data | Where-Object id -eq $memberId).name -eq 'Guncel Uye') 'Updated member is returned by list'
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(1, 3) }
    $lessons = (Send GET "/api/members/getMemberLessons/$memberId").Data.lessons
    Assert ($lessons.Count -eq 2 -and $lessons[0].name -eq 'Reformer') 'Enrollment replacement is readable with names'
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 2200 }
    Assert ((Send GET "/api/members/getMemberMonthlyFee/$memberId").Data.monthlyFee -eq 2200) 'Monthly fee update is readable'
    $due = (Send GET "/api/members/getMemberDue/$memberId/$period").Data
    Assert ($due.amount -eq 2200 -and -not $due.isPaid -and -not $due.isRecorded) 'Setting a monthly fee does not mark a period paid'
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 2200; isPaid = $true }
    $due = (Send GET "/api/members/getMemberDue/$memberId/$period").Data
    Assert ($due.isPaid -and $due.isRecorded -and $due.amount -eq 2200) 'Paid period is persisted and readable'
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 2500 }
    Assert ((Send GET "/api/members/getMemberDue/$memberId/$period").Data.amount -eq 2200) 'Fee changes preserve recorded period amount'
    Assert (-not (Send GET "/api/members/getMemberDue/$memberId/2000-01").Data.isPaid) 'Payment status is isolated by period'
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 2200; isPaid = $false }
    Assert (-not (Send GET "/api/members/getMemberDue/$memberId/$period").Data.isPaid) 'Payment status can be corrected to unpaid'
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @() }
    Assert ((Send GET "/api/members/getMemberLessons/$memberId").Data.lessons.Count -eq 0) 'Empty enrollment list removes registrations'
    $null = Send PUT '/api/trainers/updateTrainerFee/1' @{ hourlyFee = 725.50 }
    Assert ((Send GET '/api/trainers/getTrainerFee/1').Data.hourlyFee -eq 725.50) 'Trainer fee update is readable'
    Assert ((Send GET '/api/dashboard/getDashboardSummary').Data.members -eq 13) 'Dashboard count reflects member creation'

    $sessionBody.time = '25.90'
    $null = Send POST '/api/sessions/createSession' $sessionBody 400
    $sessionBody.time = '12.30'; $sessionBody.roomId = 999
    $null = Send POST '/api/sessions/createSession' $sessionBody 400
    $null = Send POST '/api/sessions/createSession' @{} 400
    $null = Send POST '/api/members/createMember' @{ name = '   ' } 400
    $null = Send POST '/api/members/createMember' @{ name = 'Ayse 2' } 400
    $null = Send PUT "/api/members/updateMember/$memberId" @{ name = '123' } 400
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = -1 } 400
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 1.001 } 400
    $null = Send PUT '/api/trainers/updateTrainerFee/1' @{} 400
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 10 } 400
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(999) } 400
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(1, 1) } 400
    $null = Send GET "/api/members/getMemberDue/$memberId/2026-13" $null 400
    $null = Send GET '/api/sessions/getSessions?date=bad' $null 400
    $null = Send GET '/api/sessions/getSessions?roomId=-1' $null 400
    $null = Send GET '/api/sessions/getSessionById/999999' $null 404
    $null = Send GET '/api/members/getMemberById/999999' $null 404
    $null = Send GET '/api/trainers/getTrainerFee/999999' $null 404
    $null = Send GET '/api/sessions/getSessions?roomId=999999' $null 404
    $null = Send PUT '/api/members/updateMember/999999' @{ name = 'Missing Member' } 404
    $sessionBody.roomId = 1
    $null = Send PUT '/api/sessions/updateSession/999999' $sessionBody 404
    Assert ((Send GET "/api/sessions/getSessionById/$sessionId").Data.time -eq '11.45') 'Rejected writes did not alter session'
    Assert ((Send GET "/api/members/getMemberMonthlyFee/$memberId").Data.monthlyFee -eq 2500) 'Rejected writes did not alter fee'

    $status = (Send GET '/api/health/getStatus').Data
    Assert (($status.storage -eq 'memory' -and $status.database -eq 'none' -and -not $status.persistent) -or ($status.storage -eq 'postgres' -and $status.database -eq 'connected' -and $status.persistent)) 'Status reports storage and database connection'

    # Kapasite, katılımcı, paket, demo ödeme ve fatura
    $null = Send PUT '/api/rooms/updateRoomCapacity/1' @{ capacity = 1 }
    $null = Send PUT '/api/rooms/updateRoomCapacity/1' @{ capacity = 0 } 400
    $paid = (Send POST '/api/payments/createPayment' @{ memberId = $memberId; item = @{ kind = 'package'; packageId = 1 }; cardToken = 'tok_demo_visa_4242'; holder = 'Test Uyesi' } 201).Data
    Assert ($paid.invoice.total -eq 2400 -and $paid.invoice.vat -eq 400 -and $paid.payment.last4 -eq '4242' -and $paid.memberPackage.remaining -eq 4) 'Package payment creates invoice and grants lessons'
    $null = Send POST '/api/payments/createPayment' @{ memberId = $memberId; item = @{ kind = 'package'; packageId = 1 }; cardToken = 'tok_demo_declined'; holder = 'Test Uyesi' } 402
    $null = Send POST '/api/payments/createPayment' @{ memberId = 1; item = @{ kind = 'due'; period = $period }; cardToken = 'tok_demo_visa_4242'; holder = 'Test Uyesi' } 409
    $booking = (Send POST '/api/sessions/createBooking/1' @{ memberId = $memberId } 201).Data
    Assert ($booking.remaining -eq 3 -and $booking.packageName -eq '4 Ders Paketi') 'Booking consumes a package lesson'
    $null = Send POST '/api/sessions/createBooking/1' @{ memberId = 2 } 409
    Assert ((Send GET '/api/sessions/getOccupancy?ids=1').Data.'1'.booked -eq 1) 'Occupancy counts bookings'
    $null = Send PUT "/api/sessions/cancelBooking/$($booking.id)"
    Assert (((Send GET "/api/members/getMemberPackages/$memberId").Data)[0].remaining -eq 4) 'Cancel refunds the lesson'
    Assert ((Send GET "/api/invoices/getInvoiceById/$($paid.invoice.id)").Data.number -eq $paid.invoice.number) 'Invoice is readable'
    $null = Send PUT '/api/rooms/updateRoomCapacity/1' @{ capacity = 10 }

    $doomed = (Send POST '/api/members/createMember' @{ name = 'Silinecek Uye' } 201).Data
    $null = Send POST '/api/sessions/createBooking/1' @{ memberId = $doomed.id } 201
    $deleted = (Send PUT "/api/members/deleteMember/$($doomed.id)").Data
    Assert ($deleted.id -eq $doomed.id -and $deleted.cancelledBookings -eq 1) 'Member delete cancels upcoming bookings'
    Assert (@((Send GET '/api/members/getMembers').Data | Where-Object id -eq $doomed.id).Count -eq 0) 'Deleted member leaves the list'
    $null = Send GET "/api/members/getMemberById/$($doomed.id)" $null 404
    $null = Send PUT "/api/members/deleteMember/$($doomed.id)" $null 404
    Assert ((Send GET "/api/invoices/getInvoiceById/$($paid.invoice.id)").Data.number -eq $paid.invoice.number) 'Invoices survive member deletion'

    $swagger = Send GET '/swagger/index.html'
    Assert ($swagger.Raw -match 'Swagger UI') 'Swagger UI HTML is served'
    $null = Send GET '/swagger/swagger-ui-bundle.js'
    $null = Send GET '/swagger/swagger-ui.css'
    $spec = (Send GET '/swagger/v1/swagger.json').Data
    Assert ($null -ne $spec.paths.'/api/dashboard/getDashboardSummary'.get -and $null -ne $spec.paths.'/api/sessions/createSession'.post) 'Swagger documents read and write routes'
    $expectedOperations = @(
        'GET /api/dashboard/getDashboardSummary',
        'GET /api/members/getMembers',
        'GET /api/members/getMemberById/{id}',
        'POST /api/members/createMember',
        'PUT /api/members/updateMember/{id}',
        'PUT /api/members/deleteMember/{id}',
        'GET /api/members/getMemberLessons/{id}',
        'PUT /api/members/updateMemberLessons/{id}',
        'GET /api/members/getMemberMonthlyFee/{id}',
        'PUT /api/members/updateMemberMonthlyFee/{id}',
        'GET /api/members/getMemberDue/{id}/{period}',
        'PUT /api/members/updateMemberDue/{id}/{period}',
        'GET /api/sessions/getTodaySessions',
        'GET /api/sessions/getSessions',
        'GET /api/sessions/getSessionById/{id}',
        'POST /api/sessions/createSession',
        'PUT /api/sessions/updateSession/{id}',
        'GET /api/rooms/getRooms',
        'GET /api/trainers/getTrainers',
        'GET /api/trainers/getTrainerFee/{id}',
        'PUT /api/trainers/updateTrainerFee/{id}',
        'GET /api/lesson-types/getLessonTypes',
        'GET /api/rooms/getRoomCapacities',
        'PUT /api/rooms/updateRoomCapacity/{id}',
        'GET /api/sessions/getOccupancy',
        'GET /api/sessions/getSessionBookings/{id}',
        'POST /api/sessions/createBooking/{id}',
        'PUT /api/sessions/cancelBooking/{id}',
        'GET /api/members/getMemberPackages/{id}',
        'GET /api/members/getUsablePackage/{id}',
        'GET /api/packages/getPackages',
        'POST /api/packages/createPackage',
        'PUT /api/packages/updatePackage/{id}',
        'POST /api/payments/createPayment',
        'GET /api/invoices/getInvoices',
        'GET /api/invoices/getInvoiceById/{id}',
        'GET /api/health/getStatus'
    )
    $actualOperations = @(foreach ($path in $spec.paths.PSObject.Properties) {
        foreach ($operation in $path.Value.PSObject.Properties) {
            "$($operation.Name.ToUpperInvariant()) $($path.Name)"
        }
    })
    Assert ($actualOperations.Count -eq 37 -and -not (Compare-Object $expectedOperations $actualOperations)) 'Swagger exposes only the 37 descriptive operations'
    $legacyOperations = @(
        'GET /api/dashboard/summary',
        'GET /api/members',
        'GET /api/members/1',
        'POST /api/members',
        'PUT /api/members/1',
        'GET /api/members/1/lessons',
        'PUT /api/members/1/lessons',
        'GET /api/members/1/monthly-fee',
        'PUT /api/members/1/monthly-fee',
        'GET /api/members/1/dues/2026-12',
        'PUT /api/members/1/dues/2026-12',
        'GET /api/sessions/today',
        'GET /api/sessions',
        'GET /api/sessions/1',
        'POST /api/sessions',
        'PUT /api/sessions/1',
        'GET /api/rooms',
        'GET /api/trainers',
        'GET /api/trainers/1/fee',
        'PUT /api/trainers/1/fee',
        'GET /api/lesson-types'
    )
    foreach ($legacy in $legacyOperations) {
        $method, $path = $legacy -split ' ', 2
        $null = Send $method $path $null 404
    }
    $cors = Send OPTIONS '/api/members/updateMember/1' $null 204 'http://localhost:5173'
    Assert ($cors.Headers -match 'Access-Control-Allow-Origin: http://localhost:5173') 'Configured React origin is allowed'
    $blocked = Send GET '/api/dashboard/getDashboardSummary' $null 200 'https://untrusted.example'
    Assert ($blocked.Headers -notmatch 'Access-Control-Allow-Origin') 'Other origins get no CORS permission'
    Write-Output "SUCCESS: $script:checks checks passed. Memory resets on restart; Postgres persists test changes."
} finally {
    $client.Dispose()
}
