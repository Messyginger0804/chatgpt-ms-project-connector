.PHONY: check check-schema check-dotnet check-docs check-workflows demo-mcp

check: check-schema check-docs check-dotnet

check-schema:
	python3 scripts/check-contracts.py

check-dotnet:
	sh scripts/check-dotnet.sh

check-docs:
	python3 scripts/check-docs.py

check-workflows:
	sh scripts/check-workflows.sh

demo-mcp:
	sh scripts/demo-mcp.sh
