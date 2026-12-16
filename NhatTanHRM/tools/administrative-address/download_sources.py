"""Explicit maintenance utility for PUBLIC source files only. Never invoked by the website."""
import pathlib
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
DEST = ROOT / 'artifacts/administrative-address/sources'
PIN = 'f584592cbd8233647affad82e005caece4f6d485'

def download(url, relative):
    path = DEST / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    request = urllib.request.Request(url, headers={'User-Agent': 'HN-Nhat-Tan-public-address-data-review'})
    with urllib.request.urlopen(request, timeout=45) as response:
        data = response.read()
    path.write_bytes(data)
    print(relative, len(data), 'bytes')

download('https://danhmuchanhchinh.nso.gov.vn/TAPTIN/BangChuyendoi%C4%90VHCmoi_cu_final.xlsx', 'official-conversion.xlsx')
base = f'https://raw.githubusercontent.com/zindont/vietnam-address-kit/{PIN}/'
for name in ['current-provinces', 'current-wards', 'legacy-provinces', 'legacy-districts', 'legacy-wards', 'mappings']:
    download(base + f'src/data/official/{name}.json', f'address-kit/{name}.json')
download(base + 'LICENSE', 'address-kit/LICENSE')
download(base + 'data/source/current-amendments-2026.json', 'address-kit/current-amendments-2026.json')
download(base + 'data/source/conversion-table.xlsx', 'address-kit/conversion-table.xlsx')
download('https://raw.githubusercontent.com/ThangLeQuoc/vietnamese-provinces-database/8b78ba5118715e1fa81769286724db79346abf52/json/vn_only_simplified_json_generated_data_vn_units.json', 'thang-current.json')
download('https://raw.githubusercontent.com/ThangLeQuoc/vietnamese-provinces-database/8b78ba5118715e1fa81769286724db79346abf52/json/vn_provinces_metadata.json', 'thang-province-metadata.json')
legacy = 'https://raw.githubusercontent.com/ThangLeQuoc/vietnamese-provinces-database/fc33b7411ec4e3697817fab8118718a8d39ef090/'
download(legacy + 'json/simplified_json_generated_data_vn_units.json', 'thang-legacy.json')
download(legacy + 'LICENSE', 'LICENSE-thang-legacy.txt')
