#!/bin/bash

echo "Enter the mod name:"
read -r mod_name
old_name=TruckTrek

rm -rf "$old_name/obj" "$old_name/bin"

# Execute the search and replace recursively
find . -type f -not -path '*/.*' -exec sed -i "s|$old_name|$mod_name|g" {} +

echo "Replacement complete!"


find . -depth -name "*$old_name*" | while read -r path; do
    # Get the directory part and the file/folder name part
    dir=$(dirname "$path")
    base=$(basename "$path")

    # Replace the string only in the name, not the parent folders
    new_base="${base//$old_name/$mod_name}"
    echo Renaming "$path -> $dir/$new_base"

    # Execute the rename
    mv "$path" "$dir/$new_base"
done
echo "Rename complete!"

read -p "Do you want to commit changes? [Y/n]: " yn
# If the input is empty, default it to 'y'
yn=${yn:-y}

    if [[ "$yn" == [Yy]* ]]; then
        echo "Proceeding..."
        git init
        git add .
        git commit -m "Init mod $mod_name"
    else
        echo "No commit"
    fi