"""Plan common IDs using verified production bindings; never mutate data."""
import json
from collections import defaultdict
from pathlib import Path

root=Path('artifacts/face-url-readback')
metadata=json.loads((root/'uniform-id-metadata.json').read_text(encoding='utf-8-sig'))
inventory=json.loads((root/'uniform-id-inventory.json').read_text(encoding='utf-8'))
physical={d['deviceId']:d for d in inventory['devices']}
bindings=metadata['Bindings']
common={r['EmployeeId']:r['DeviceEmployeeCode'] for r in metadata['Common'] if r['IsActive'] and not r.get('EffectiveTo')}
plans=[]
for person in metadata['Employees']:
    if not person['isActive']:continue
    eid=person['EmployeeID']
    verified={b['DeviceEmployeeCode'] for b in bindings if b['EmployeeId']==eid and b['DeviceId']!=22 and b['State']=='UserVerified'}
    if eid in common and (not verified or verified=={common[eid]}):target=common[eid]
    elif len(verified)==1:target=next(iter(verified))
    else:
        print(json.dumps({'employeeCode':person['EmployeeCode'],'state':'AwaitingVerifiedProductionId'},ensure_ascii=False))
        continue
    steps=[]
    for device in metadata['Devices']:
        did=device['Id'];snapshot=physical.get(did)
        binding=next((b for b in bindings if b['EmployeeId']==eid and b['DeviceId']==did),None)
        if not snapshot or snapshot['state']!='Completed':state='DeferredTest' if did==22 else 'DeferredOffline'
        else:
            users=snapshot['users'];occupied=[u for u in users if u['code'].isdigit() and int(u['code'])==int(target)]
            same=[u for u in users if u['employeeId']==eid and not u['conflict']]
            if len(occupied)>1:state='AmbiguousId'
            elif occupied and (occupied[0]['employeeId']!=eid or occupied[0]['conflict']):state='OccupiedByOther'
            elif occupied:state='AlreadyPresent'
            elif same:state='NeedsMove'
            else:state='Create'
        steps.append({'deviceId':did,'state':state,'currentId':binding['DeviceEmployeeCode'] if binding else None})
    plans.append({'employeeId':eid,'employeeCode':person['EmployeeCode'],'commonId':target,'hasCommonId':eid in common,'devices':steps})
owners=defaultdict(list)
for person in plans:owners[int(person['commonId'])].append(person['employeeCode'])
if any(len(v)>1 for v in owners.values()):raise RuntimeError('Proposed common IDs overlap employees.')
counts=defaultdict(int)
for person in plans:
    for step in person['devices']:counts[step['state']]+=1
result={'employees':plans,'summary':{'employees':len(plans),'newCommonMappings':sum(not p['hasCommonId'] for p in plans),'steps':dict(counts)}}
(root/'uniform-id-plan.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result['summary'],ensure_ascii=False))
for person in plans:
    problems=[s for s in person['devices'] if s['state'] in ('OccupiedByOther','NeedsMove','AmbiguousId')]
    if problems:print(json.dumps({'employeeCode':person['employeeCode'],'commonId':person['commonId'],'problems':problems},ensure_ascii=False))
