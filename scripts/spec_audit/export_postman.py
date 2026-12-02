"""Generate a local Postman handoff from the verified running API Swagger snapshot."""
from pathlib import Path
import json,re
ROOT=Path(__file__).resolve().parents[2]
folder=ROOT/'docs/api';spec=json.loads((folder/'openapi.json').read_text(encoding='utf-8-sig'))
schemas=spec.get('components',{}).get('schemas',{})
def sample(schema,depth=0):
    if depth>3:return None
    if '$ref'in schema:return sample(schemas[schema['$ref'].split('/')[-1]],depth+1)
    if 'example'in schema:return schema['example']
    if 'default'in schema:return schema['default']
    if schema.get('enum'):return schema['enum'][0]
    t=schema.get('type')
    if t=='object' or 'properties'in schema:return {k:sample(v,depth+1) for k,v in schema.get('properties',{}).items()}
    if t=='array':return [sample(schema.get('items',{}),depth+1)]
    if t in {'integer','number'}:return max(schema.get('minimum',1),1)
    if t=='boolean':return True
    fmt=schema.get('format')
    return {'uuid':'00000000-0000-0000-0000-000000000001','date':'2026-12-03','date-time':'2026-12-03T00:00:00Z','email':'synthetic@example.test'}.get(fmt,'synthetic')
items=[]
for path,definition in spec['paths'].items():
 for method,operation in definition.items():
    if method not in {'get','post','patch','put','delete','head','options'}:continue
    url='{{baseUrl}}'+re.sub(r'\{([^}]+)\}',lambda m:'{{'+m[1]+'}}',path)
    request={'method':method.upper(),'header':[{'key':'Accept','value':'application/json'}],
             'url':url,'description':'Generated from docs/api/openapi.json. Replace synthetic IDs/data for the selected scenario; never use real member data.'}
    if operation.get('security')==[]:request['auth']={'type':'noauth'}
    content=operation.get('requestBody',{}).get('content',{})
    schema=content.get('application/json',{}).get('schema')
    if schema:
        body=sample(schema)
        if path.endswith('/auth/login'):body={'login':'{{login}}','password':'{{password}}'}
        elif path.endswith('/auth/refresh'):body={'refreshToken':'{{refreshToken}}'}
        request['header'].append({'key':'Content-Type','value':'application/json'})
        request['body']={'mode':'raw','raw':json.dumps(body,ensure_ascii=False,indent=2),'options':{'raw':{'language':'json'}}}
    event=[{'listen':'test','script':{'type':'text/javascript','exec':['pm.test("Response does not fail unexpectedly", function () { pm.expect(pm.response.code).to.be.below(500); });']}}]
    if path.endswith('/auth/login') or path.endswith('/auth/refresh'):
        event[0]['script']['exec'] += ['if (pm.response.code === 200) { const body = pm.response.json(); const data = body.data || body; pm.environment.set("accessToken", data.accessToken); pm.environment.set("refreshToken", data.refreshToken); }']
    items.append({'name':method.upper()+' '+path,'request':request,'event':event,'response':[]})
collection={'info':{'name':'Sports Center Management v1 — verified API handoff','schema':'https://schema.getpostman.com/json/collection/v2.1.0/collection.json'},'auth':{'type':'bearer','bearer':[{'key':'token','value':'{{accessToken}}','type':'string'}]},'item':items}
(folder/'SportsCenterManagement.postman_collection.json').write_text(json.dumps(collection,ensure_ascii=False,indent=2),encoding='utf-8')
values=[{'key':k,'value':v,'enabled':True,'type':'secret' if k in {'password','accessToken','refreshToken'} else 'default'} for k,v in {'baseUrl':'http://localhost:5184','login':'','password':'','accessToken':'','refreshToken':'','id':'','memberId':'','provider':''}.items()]
(folder/'Local.postman_environment.json').write_text(json.dumps({'name':'Sports Center local (enter synthetic account credentials)','values':values,'_postman_variable_scope':'environment'},indent=2),encoding='utf-8')
print(f'Exported {len(items)} operations, no credentials or tokens embedded.')
