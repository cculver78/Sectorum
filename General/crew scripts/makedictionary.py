import csv

def csv_to_csharp_dict(file_name):
    # Open the CSV file
    with open(file_name, 'r') as csv_file:
        # Use the csv module to read the file
        reader = csv.reader(csv_file)
        headers = next(reader)

        # Create a dictionary to hold the data
        data_dict = {}

        # Iterate over the remaining lines
        for row in reader:
            if row:  # check if row is not empty
                # Create a tuple for each row
                data_entry = tuple(row[i] for i in range(len(headers)))

                # Add the tuple to the dictionary
                if data_entry[3] in data_dict:
                    data_dict[data_entry[3]].append(data_entry[:3])
                else:
                    data_dict[data_entry[3]] = [data_entry[:3]]

    # Convert the dictionary to a C#-like string
    csharp_dict = ""
    for key, value in data_dict.items():
        csharp_dict += '{ "' + key + '", new List<(string, string, string)> {\n'
        for entry in value:
            csharp_dict += f'        ("{entry[0]}", "{entry[2]}", "{entry[1]}"),\n'
        csharp_dict = csharp_dict[:-2]  # remove the last comma and space
        csharp_dict += ' }},\n\n'
    csharp_dict = csharp_dict[:-2]  # remove the last comma and space
    csharp_dict += "\n}"


    return csharp_dict

# Read the CSV file and convert it to a C# dictionary
csharp_dict = csv_to_csharp_dict('output.csv')

# Write the C# dictionary to a file
with open('dictionary.txt', 'w') as file:
    file.write(csharp_dict)
