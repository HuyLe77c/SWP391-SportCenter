"""Seed demo/test data into a running SportsCenterManagement API.

Creates: 2 sports, 3 membership plans, coach + receptionist employees (linked to the
seeded accounts), 1 published class with 3 upcoming sessions assigned to the coach,
1 paid membership for the selected member and 1 booking on the first session.

Idempotent: existing rows are matched by code / email / class code and reused.
Run:  python scripts/seed-test-data.py [--base http://127.0.0.1:5184]
"""

import argparse
from getpass import getpass
import json
import sys
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone


SPORTS = [
    ("YOGA", "Yoga", "Yoga co ban va nang cao cho moi trinh do."),
    ("BOXING", "Boxing", "Boxing the luc, ky thuat co ban."),
]

PLANS = [
    ("BASIC1M", "Goi Basic 1 thang", 500000, 1, "Month",
     [{"type": "GymAccess", "isUnlimited": True, "description": "Tap gym khong gioi han"}]),
    ("GROUP3M", "Goi Group Class 3 thang", 1350000, 3, "Month",
     [{"type": "GroupClass", "value": 12, "unit": "buoi", "description": "12 buoi group class"},
      {"type": "GymAccess", "isUnlimited": True, "description": "Tap gym khong gioi han"}]),
    ("PRO12M", "Goi Pro 12 thang", 4800000, 12, "Month",
     [{"type": "GymAccess", "isUnlimited": True, "description": "Tap gym khong gioi han"},
      {"type": "GroupClass", "isUnlimited": True, "description": "Group class khong gioi han"},
      {"type": "PersonalTraining", "value": 4, "unit": "buoi", "description": "4 buoi PT"}]),
]

EMPLOYEES = [
    ("Coach Demo", "0901000001", "Coach", "Coach",
     {"specialization": "Yoga & Boxing", "yearsOfExperience": 5, "biography": "HLV demo", "isPublic": True}),
    ("Le Tan Demo", "0901000002", "Receptionist", "Receptionist", None),
]

CLASSES = [
    ("YOGA-BEGINNER", "Yoga Beginner", "YOGA", "Beginner", 20, 60),
    ("BOXING-FIT", "Boxing Fitness", "BOXING", "All levels", 16, 75),
]


def call(base, method, path, body=None, token=None, headers=None):
    data = json.dumps(body).encode() if body is not None else None
    request = urllib.request.Request(base + path, data=data, method=method)
    request.add_header("Content-Type", "application/json")
    if token:
        request.add_header("Authorization", "Bearer " + token)
    for key, value in (headers or {}).items():
        request.add_header(key, value)
    try:
        with urllib.request.urlopen(request, timeout=60) as response:
            raw = response.read().decode()
            return response.status, (json.loads(raw) if raw.strip() else {})
    except urllib.error.HTTPError as error:
        raw = error.read().decode()
        try:
            return error.code, json.loads(raw)
        except json.JSONDecodeError:
            return error.code, {"raw": raw}


def ok(status, payload, label):
    if 200 <= status < 300:
        return payload.get("data", payload)
    print(f"  !! {label} -> HTTP {status}: {json.dumps(payload, ensure_ascii=False)[:400]}")
    return None


def login(base, account, label):
    status, payload = call(base, "POST", "/auth/login", {"login": account[0], "password": account[1]})
    data = ok(status, payload, f"login {label}")
    if not data:
        sys.exit(f"Khong dang nhap duoc {label} ({account[0]}).")
    return data["accessToken"], data


def prompt_login(base, role):
    email = input(f"{role} email: ").strip()
    token, account = login(base, (email, getpass(f"{role} password: ")), role)
    if role not in account.get("roles", []):
        sys.exit(f"{email} does not have the {role} role.")
    return token, {**account, "email": email}


def items(data):
    if isinstance(data, list):
        return data
    return (data or {}).get("items", [])


def existing(items, predicate):
    for item in items or []:
        if predicate(item):
            return item
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="http://127.0.0.1:5184")
    args = parser.parse_args()
    base = args.base.rstrip("/") + "/api/v1"

    admin_token, _ = prompt_login(base, "CenterManager")
    member_token, member_me = prompt_login(base, "Member")
    reception_token, reception_me = prompt_login(base, "Receptionist")
    _, coach_me = prompt_login(base, "Coach")
    employee_accounts = {"Coach": coach_me, "Receptionist": reception_me}
    member_email = member_me["email"]

    # 1. Sports (Activities)
    print("== Sports")
    status, payload = call(base, "GET", "/sports?pageSize=100", token=admin_token)
    sports = items(ok(status, payload, "list sports")) if status < 300 else []
    sport_ids = {}
    for code, name, description in SPORTS:
        found = existing(sports, lambda s, c=code: s.get("code") == c)
        if found:
            sport_ids[code] = found["sportId"]
            print(f"  = {code} da co ({found['sportId']})")
            continue
        status, payload = call(base, "POST", "/sports",
                               {"code": code, "name": name, "description": description}, admin_token)
        created = ok(status, payload, f"create sport {code}")
        if created:
            sport_ids[code] = created["sportId"]
            print(f"  + {code} {created['sportId']}")

    # 2. Membership plans
    print("== Plans")
    status, payload = call(base, "GET", "/plans?pageSize=100", token=admin_token)
    plans = items(ok(status, payload, "list plans")) if status < 300 else []
    plan_ids = {}
    for code, name, price, value, unit, benefits in PLANS:
        found = existing(plans, lambda p, c=code: p.get("code") == c)
        if found:
            plan_ids[code] = found["planId"]
            print(f"  = {code} da co ({found['planId']})")
            continue
        status, payload = call(base, "POST", "/plans", {
            "code": code, "name": name, "description": name, "price": price,
            "durationValue": value, "durationUnit": unit, "benefits": benefits, "isActive": True,
        }, admin_token)
        created = ok(status, payload, f"create plan {code}")
        if created:
            plan_ids[code] = created["planId"]
            print(f"  + {code} {created['planId']} ({price:,.0f} VND)")

    # 3. Employees for the seeded coach/receptionist accounts
    print("== Employees")
    status, payload = call(base, "GET", "/employees?pageSize=100", token=admin_token)
    employees = items(ok(status, payload, "list employees")) if status < 300 else []
    employee_ids = {}
    for full_name, phone, position, role, coach_profile in EMPLOYEES:
        me = employee_accounts[role]
        email = me["email"]
        found = existing(employees, lambda e: e.get("userId") == me["userId"])
        if found:
            employee_ids[role] = found["employeeId"]
            print(f"  = {email} da co ({found['employeeId']})")
            continue
        body = {"fullName": full_name, "phoneNumber": phone, "email": email,
                "position": position, "role": role, "userId": me["userId"]}
        if coach_profile:
            body["coachProfile"] = coach_profile
        status, payload = call(base, "POST", "/employees", body, admin_token)
        created = ok(status, payload, f"create employee {email}")
        if created:
            employee_ids[role] = created["employeeId"]
            print(f"  + {email} {created['employeeId']} ({created.get('employeeNumber')})")

    coach_id = employee_ids.get("Coach")

    # 4. Published classes
    print("== Classes")
    status, payload = call(base, "GET", "/classes?pageSize=100", token=admin_token)
    classes = items(ok(status, payload, "list classes")) if status < 300 else []
    class_ids = {}
    for code, name, sport_code, level, capacity, minutes in CLASSES:
        found = existing(classes, lambda c, n=name: c.get("className") == n)
        if found:
            class_ids[code] = found["classId"]
            print(f"  = {name} da co ({found['classId']}, {found['status']})")
            if found.get("status") == "Draft":
                status, payload = call(base, "POST", f"/classes/{found['classId']}/publish", None, admin_token)
                ok(status, payload, f"publish {name}")
            continue
        sport_id = sport_ids.get(sport_code)
        if not sport_id:
            print(f"  !! thieu sport {sport_code}, bo qua {name}")
            continue
        status, payload = call(base, "POST", "/classes", {
            "sportId": sport_id, "code": code, "className": name,
            "description": f"Lop {name} demo", "level": level,
            "defaultCapacity": capacity, "defaultDurationMinutes": minutes,
        }, admin_token)
        created = ok(status, payload, f"create class {name}")
        if not created:
            continue
        class_ids[code] = created["classId"]
        status, payload = call(base, "POST", f"/classes/{created['classId']}/publish", None, admin_token)
        published = ok(status, payload, f"publish {name}")
        print(f"  + {name} {created['classId']} -> {(published or {}).get('status')}")

    # 5. Upcoming sessions assigned to the coach
    print("== Sessions")
    status, payload = call(base, "GET", "/class-sessions?pageSize=100", token=admin_token)
    sessions = items(ok(status, payload, "list sessions")) if status < 300 else []
    now = datetime.now(timezone.utc)
    created_sessions = []
    for index, (code, name, _sport, _level, capacity, _minutes) in enumerate(CLASSES):
        class_id = class_ids.get(code)
        if not class_id:
            continue
        for day_offset in (1, 3, 5):
            start = (now + timedelta(days=day_offset)).replace(hour=11 + index, minute=0, second=0, microsecond=0)
            found = existing(sessions, lambda s, cid=class_id, at=start:
                             s.get("classId") == cid and abs(
                                 datetime.fromisoformat(s["startAt"].replace("Z", "+00:00")) - at
                             ) < timedelta(minutes=1))
            if found:
                created_sessions.append(found)
                print(f"  = {name} {found['startAt']} ({found['sessionId']})")
                continue
            body = {"classId": class_id, "startAt": start.isoformat().replace("+00:00", "Z"),
                    "capacity": capacity, "location": "Phong tap 1", "notes": "Session demo"}
            if coach_id:
                body["coachId"] = coach_id
            status, payload = call(base, "POST", "/class-sessions", body, admin_token)
            created = ok(status, payload, f"create session {name} {start.date()}")
            if created:
                created_sessions.append(created)
                print(f"  + {name} {created['startAt']} ({created['sessionId']})")

    # 6. Member profile for the seeded member account
    print(f"== Ho so hoi vien cho {member_email}")
    status, payload = call(base, "GET", "/members?pageSize=100", token=admin_token)
    all_members = items(ok(status, payload, "list members")) if status < 300 else []
    profile = existing(all_members, lambda m: m.get("userId") == member_me.get("userId"))
    if profile:
        print(f"  = da co ho so {profile.get('memberNumber')} ({profile.get('memberId')})")
    else:
        status, payload = call(base, "POST", "/members", {
            "fullName": "Member Demo",
            "email": member_email,
            "phoneNumber": "0901000003",
            "userId": member_me.get("userId"),
            "notes": "Tai khoan test",
        }, admin_token)
        profile = ok(status, payload, "create member profile")
        if profile:
            print(f"  + ho so {profile.get('memberNumber')} ({profile.get('memberId')})")

    # 7. Membership for the selected member (cash purchase + staff confirmation)
    print(f"== Membership cua {member_email}")
    member_id = (profile or {}).get("memberId") or member_me.get("memberId")
    status, payload = call(base, "GET", "/memberships?pageSize=100", token=admin_token)
    memberships = items(ok(status, payload, "list memberships")) if status < 300 else []
    active = existing(memberships, lambda m: m.get("memberId") == member_id
                      and m.get("status") in ("Active", "Scheduled"))
    if active:
        print(f"  = da co membership {active.get('membershipNumber')} ({active.get('status')})")
    elif plan_ids:
        plan_code = "GROUP3M" if "GROUP3M" in plan_ids else next(iter(plan_ids))
        status, payload = call(base, "POST", "/memberships/purchase",
                               {"planId": plan_ids[plan_code], "paymentMethod": "Cash"},
                               member_token, {"Idempotency-Key": str(uuid.uuid4())})
        payment = ok(status, payload, "start purchase")
        if payment:
            print(f"  + payment {payment['paymentNumber']} ({payment['status']}) {payment['amount']:,.0f} VND")
            body = {"amount": payment["amount"]}
            if employee_ids.get("Receptionist"):
                body["receivedByEmployeeId"] = employee_ids["Receptionist"]
            status, payload = call(base, "POST", f"/payments/{payment['paymentId']}/cash-confirmation",
                                   body, reception_token)
            confirmed = ok(status, payload, "confirm cash")
            if confirmed:
                print(f"  + payment {confirmed['paymentNumber']} -> {confirmed['status']}")

    # 8. Booking on the first upcoming session
    print("== Booking")
    status, payload = call(base, "GET", "/bookings/my", token=member_token)
    bookings = items(ok(status, payload, "my bookings")) if status < 300 else []
    target = None
    for session in created_sessions:
        if datetime.fromisoformat(session["startAt"].replace("Z", "+00:00")) > now:
            target = session
            break
    if not target:
        print("  !! khong co session sap toi de dat")
    elif existing(bookings, lambda b: b.get("sessionId") == target["sessionId"] and b.get("status") != "Cancelled"):
        print("  = da co booking cho session nay")
    else:
        status, payload = call(base, "POST", "/bookings", {"sessionId": target["sessionId"]}, member_token)
        booking = ok(status, payload, "create booking")
        if booking:
            print(f"  + booking {booking.get('bookingNumber')} session {target['sessionId']}")

    print("\nHoan tat seed du lieu test.")


if __name__ == "__main__":
    main()
