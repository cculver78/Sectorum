import pandas as pd

def count_races(csv_file):
    # Read the CSV file
    df = pd.read_csv(csv_file)

    # Count the number of times each unique race appears
    race_counts = df['Race'].value_counts()

    # Convert the Series to a DataFrame and reset the index
    race_counts_df = race_counts.reset_index()

    # Rename the columns
    race_counts_df.columns = ['Race', 'Count']

    return race_counts_df

# Usage
csv_file = 'output.csv'  # replace with your csv file path
print(count_races(csv_file))
